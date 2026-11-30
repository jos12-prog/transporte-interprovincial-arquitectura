using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using TransportPlatform.Modules.AuditNotifications.Application.Contracts;
using TransportPlatform.Modules.AuditNotifications.Application.UseCases;
using TransportPlatform.Shared.Contracts.Health;

namespace TransportPlatform.Modules.AuditNotifications.Infrastructure.RabbitMq;

public sealed class RabbitMqNotificationConsumer(IServiceScopeFactory scopes, IConfiguration configuration,
    ILogger<RabbitMqNotificationConsumer> logger, IBackgroundWorkerHealthRegistry health) : BackgroundService
{
    public const string MainQueue = "notifications.online-sale-confirmed";
    public const string RetryQueue = "notifications.online-sale-confirmed.retry";
    public const string DeadQueue = "notifications.online-sale-confirmed.dead";
    private const string EventsExchange = "transport.events";
    private const string RetryExchange = "transport.notifications.retry";
    private const string DeadExchange = "transport.notifications.dead";
    private readonly ConnectionFactory _factory = new()
    {
        HostName = configuration["RABBITMQ_HOST"] ?? "rabbitmq",
        Port = int.TryParse(configuration["RABBITMQ_PORT"], out var port) ? port : 5672,
        UserName = configuration["RABBITMQ_USER"] ?? "guest",
        Password = configuration["RABBITMQ_PASSWORD"] ?? "guest",
        AutomaticRecoveryEnabled = true,
        TopologyRecoveryEnabled = true
    };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await _factory.CreateConnectionAsync(stoppingToken);
                await using var channel = await connection.CreateChannelAsync(new CreateChannelOptions(true, true, null, null), stoppingToken);
                await DeclareTopologyAsync(channel, stoppingToken);
                await channel.BasicQosAsync(0, 8, false, stoppingToken);
                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, delivery) => await ProcessDeliveryAsync(channel, delivery, stoppingToken);
                await channel.BasicConsumeAsync(MainQueue, autoAck: false, consumer, stoppingToken);
                while (!stoppingToken.IsCancellationRequested && connection.IsOpen)
                {
                    health.Beat("whatsapp-consumer");
                    await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception)
            {
                logger.LogError("Notification consumer disconnected. ErrorType={ErrorType}", exception.GetType().Name);
                await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
            }
        }
    }

    public static async Task DeclareTopologyAsync(IChannel channel, CancellationToken cancellationToken)
    {
        await channel.ExchangeDeclareAsync(EventsExchange, ExchangeType.Topic, true, false, cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(RetryExchange, ExchangeType.Direct, true, false, cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(DeadExchange, ExchangeType.Direct, true, false, cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(MainQueue, true, false, false, new Dictionary<string, object?>
        {
            ["x-dead-letter-exchange"] = RetryExchange,
            ["x-dead-letter-routing-key"] = "retry"
        }, cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(RetryQueue, true, false, false, new Dictionary<string, object?>
        {
            ["x-message-ttl"] = 30000,
            ["x-dead-letter-exchange"] = EventsExchange,
            ["x-dead-letter-routing-key"] = "OnlineSaleConfirmed"
        }, cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(DeadQueue, true, false, false, null, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(MainQueue, EventsExchange, "OnlineSaleConfirmed", cancellationToken: cancellationToken);
        await channel.QueueBindAsync(RetryQueue, RetryExchange, "retry", cancellationToken: cancellationToken);
        await channel.QueueBindAsync(DeadQueue, DeadExchange, "dead", cancellationToken: cancellationToken);
    }

    private async Task ProcessDeliveryAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken cancellationToken)
    {
        var messageId = Guid.TryParse(delivery.BasicProperties.MessageId, out var parsed) ? parsed : Guid.Empty;
        try
        {
            var notification = ParseEvent(delivery.Body.ToArray(), messageId);
            await using var scope = scopes.CreateAsyncScope();
            var useCase = scope.ServiceProvider.GetRequiredService<ProcessOnlineSaleConfirmedUseCase>();
            var result = await useCase.ExecuteAsync(notification, cancellationToken);
            if (result == NotificationProcessingResult.RetryableFailure)
            {
                if (GetRetryCount(delivery) >= 5)
                    await DeadLetterAsync(channel, delivery, cancellationToken);
                else
                    await channel.BasicNackAsync(delivery.DeliveryTag, false, false, cancellationToken);
                return;
            }
            await channel.BasicAckAsync(delivery.DeliveryTag, false, cancellationToken);
            logger.LogInformation("Notification message handled. MessageId={MessageId} Result={Result}", messageId, result);
        }
        catch (JsonException)
        {
            await DeadLetterAsync(channel, delivery, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Notification message processing failed. MessageId={MessageId} ErrorType={ErrorType}",
                messageId, exception.GetType().Name);
            if (GetRetryCount(delivery) >= 5)
                await DeadLetterAsync(channel, delivery, cancellationToken);
            else
                await channel.BasicNackAsync(delivery.DeliveryTag, false, false, cancellationToken);
        }
    }

    private static async Task DeadLetterAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken cancellationToken)
    {
        var properties = new BasicProperties { MessageId = delivery.BasicProperties.MessageId,
            Type = delivery.BasicProperties.Type, ContentType = delivery.BasicProperties.ContentType,
            DeliveryMode = DeliveryModes.Persistent };
        await channel.BasicPublishAsync(DeadExchange, "dead", true, properties, delivery.Body, cancellationToken);
        await channel.BasicAckAsync(delivery.DeliveryTag, false, cancellationToken);
    }

    private static int GetRetryCount(BasicDeliverEventArgs delivery)
    {
        if (delivery.BasicProperties.Headers is not { } headers || !headers.TryGetValue("x-death", out var value) ||
            value is not IList<object> deaths) return 0;
        foreach (var death in deaths)
            if (death is IDictionary<string, object> item && item.TryGetValue("count", out var count))
                return Convert.ToInt32(count, System.Globalization.CultureInfo.InvariantCulture);
        return 0;
    }

    private static OnlineSaleConfirmedNotification ParseEvent(byte[] body, Guid messageId)
    {
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        var saleCode = root.GetProperty("saleCode").GetString() ?? string.Empty;
        if (!root.TryGetProperty("notification", out var notification) || notification.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            return new OnlineSaleConfirmedNotification(messageId, saleCode, false, null, null, string.Empty,
                string.Empty, DateTimeOffset.UtcNow, []);
        return new OnlineSaleConfirmedNotification(messageId, saleCode,
            notification.TryGetProperty("whatsappConsent", out var consent) && consent.GetBoolean(),
            ReadString(notification, "passengerFirstName"), ReadString(notification, "contactPhone"),
            ReadString(notification, "origin") ?? string.Empty, ReadString(notification, "destination") ?? string.Empty,
            notification.GetProperty("departureAtUtc").GetDateTimeOffset(),
            notification.GetProperty("seatNumbers").EnumerateArray().Select(value => value.GetInt32()).ToArray());
    }

    private static string? ReadString(JsonElement json, string name) =>
        json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
