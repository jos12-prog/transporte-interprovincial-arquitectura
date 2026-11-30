using System.Text;
using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;

namespace TransportPlatform.Modules.SalesPayments.Infrastructure.Outbox;

public sealed class RabbitMqOutboxTransport(IConfiguration configuration) : IOutboxRabbitTransport, IAsyncDisposable
{
    private readonly ConnectionFactory _factory = new()
    {
        HostName = configuration["RABBITMQ_HOST"] ?? "rabbitmq",
        Port = int.TryParse(configuration["RABBITMQ_PORT"], out var port) ? port : 5672,
        UserName = configuration["RABBITMQ_USER"] ?? "guest",
        Password = configuration["RABBITMQ_PASSWORD"] ?? "guest",
        AutomaticRecoveryEnabled = true,
        TopologyRecoveryEnabled = true
    };
    private IConnection? _connection;
    private readonly SemaphoreSlim _connectionLock = new(1, 1);

    public async Task PublishConfirmedAsync(string exchange, string routingKey, Guid messageId, string eventType,
        string jsonPayload, CancellationToken cancellationToken)
    {
        var connection = await GetConnectionAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(true, true, null, null), cancellationToken);
        await channel.ExchangeDeclareAsync(exchange, ExchangeType.Topic, durable: true, autoDelete: false,
            arguments: null, cancellationToken: cancellationToken);
        var properties = new BasicProperties
        {
            MessageId = messageId.ToString("D"),
            Type = eventType,
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent,
            Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds())
        };
        // With confirmation tracking enabled, BasicPublishAsync completes only after broker confirmation.
        await channel.BasicPublishAsync(exchange, routingKey, mandatory: true, properties,
            Encoding.UTF8.GetBytes(jsonPayload), cancellationToken);
    }

    private async Task<IConnection> GetConnectionAsync(CancellationToken cancellationToken)
    {
        if (_connection is { IsOpen: true }) return _connection;
        await _connectionLock.WaitAsync(cancellationToken);
        try
        {
            if (_connection is not { IsOpen: true })
            {
                if (_connection is not null) await _connection.DisposeAsync();
                _connection = await _factory.CreateConnectionAsync(cancellationToken);
            }
            return _connection;
        }
        finally { _connectionLock.Release(); }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null) await _connection.DisposeAsync();
        _connectionLock.Dispose();
    }
}
