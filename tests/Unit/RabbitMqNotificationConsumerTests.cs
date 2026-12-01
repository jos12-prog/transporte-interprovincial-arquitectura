using System.Text;
using System.Text.Json;
using TransportPlatform.Host;
using TransportPlatform.Modules.AuditNotifications.Application.Contracts;
using TransportPlatform.Modules.AuditNotifications.Application.UseCases;
using TransportPlatform.Modules.AuditNotifications.Infrastructure.RabbitMq;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class RabbitMqNotificationConsumerTests
{
    [Fact]
    public async Task ParsesActualOnlineCoordinatorPascalCasePayloadAndSendsTemplate()
    {
        var payload = JsonSerializer.Serialize(new
        {
            saleId = Guid.NewGuid(),
            saleCode = "RA-V000001",
            companyId = Guid.NewGuid(),
            agencyId = Guid.NewGuid(),
            tripId = Guid.NewGuid(),
            ticketCodes = new[] { "RA-T000001" },
            notification = PascalCaseNotification()
        });

        await AssertGatewayCallAsync(payload);
    }

    [Fact]
    public async Task ParsesCounterSaleCoordinatorPascalCasePayloadAndSendsTemplate()
    {
        var payload = JsonSerializer.Serialize(new
        {
            saleCode = "RA-V000001",
            notification = PascalCaseNotification()
        });

        await AssertGatewayCallAsync(payload);
    }

    [Fact]
    public async Task ParsesCamelCasePayloadAndSendsTemplate()
    {
        var payload = """{"saleCode":"RA-V000001","notification":{"whatsappConsent":true,"whatsappConsentAtUtc":"2026-12-01T12:00:00Z","passengerFirstName":"Ana","contactPhone":"987654321","origin":"Ayacucho","destination":"Huanta","departureAtUtc":"2026-12-01T14:00:00Z","seatNumbers":[8,3]}}""";

        await AssertGatewayCallAsync(payload);
    }

    [Fact]
    public async Task SkipsActualOnlinePayloadWithoutConsentInsteadOfDeadLettering()
    {
        var payload = JsonSerializer.Serialize(new
        {
            saleCode = "RA-V000002",
            notification = new
            {
                WhatsappConsent = false,
                WhatsappConsentAtUtc = (DateTimeOffset?)null,
                PassengerFirstName = (string?)null,
                ContactPhone = (string?)null,
                Origin = "Ayacucho",
                Destination = "Huanta",
                DepartureAtUtc = DateTimeOffset.Parse("2026-12-01T14:00:00Z"),
                SeatNumbers = new[] { 4 }
            }
        });

        var notification = RabbitMqNotificationConsumer.ParseEvent(Encoding.UTF8.GetBytes(payload), Guid.NewGuid());
        var gateway = new RecordingGateway();
        var result = await new ProcessOnlineSaleConfirmedUseCase(gateway, new RecordingDeliveries()).ExecuteAsync(notification);

        Assert.Equal(NotificationProcessingResult.Skipped, result);
        Assert.Null(gateway.Request);
    }

    [Fact]
    public void SendsMalformedRequiredFieldsToJsonExceptionPath()
    {
        var payload = """{"saleCode":"RA-V000001","notification":{"WhatsappConsent":true,"WhatsappConsentAtUtc":"2026-12-01T12:00:00Z","PassengerFirstName":"Ana","ContactPhone":"987654321","Origin":"Ayacucho","Destination":"Huanta","DepartureAtUtc":"2026-12-01T14:00:00Z"}}""";

        Assert.Throws<JsonException>(() => RabbitMqNotificationConsumer.ParseEvent(Encoding.UTF8.GetBytes(payload), Guid.NewGuid()));
    }

    private static object PascalCaseNotification() => new
    {
        WhatsappConsent = true,
        WhatsappConsentAtUtc = DateTimeOffset.Parse("2026-12-01T12:00:00Z"),
        PassengerFirstName = "Ana",
        ContactPhone = "987654321",
        Origin = "Ayacucho",
        Destination = "Huanta",
        DepartureAtUtc = DateTimeOffset.Parse("2026-12-01T14:00:00Z"),
        SeatNumbers = new[] { 8, 3 }
    };

    private static async Task AssertGatewayCallAsync(string payload)
    {
        var messageId = Guid.NewGuid();
        var notification = RabbitMqNotificationConsumer.ParseEvent(Encoding.UTF8.GetBytes(payload), messageId);
        var gateway = new RecordingGateway();
        var result = await new ProcessOnlineSaleConfirmedUseCase(gateway, new RecordingDeliveries())
            .ExecuteAsync(notification);

        Assert.Equal(NotificationProcessingResult.Sent, result);
        var request = Assert.IsType<NotificationTemplateRequest>(gateway.Request);
        Assert.Equal("51987654321", request.RecipientE164);
        Assert.Equal("pasaje_confirmado", request.TemplateName);
        Assert.Equal("es", request.Language);
        Assert.Equal(new[] { "Ana", "Ayacucho", "Huanta", "01/12/2026 09:00", "3, 8", "RA-V000001" }, request.BodyParameters);
    }

    private sealed class RecordingGateway : INotificationGateway
    {
        public NotificationTemplateRequest? Request { get; private set; }

        public Task<NotificationGatewayResult> SendTemplateAsync(NotificationTemplateRequest request,
            CancellationToken cancellationToken = default)
        {
            Request = request;
            return Task.FromResult(new NotificationGatewayResult(true, false, "wamid.test"));
        }
    }

    private sealed class RecordingDeliveries : INotificationDeliveryRepository
    {
        public Task<bool> TryBeginAsync(Guid messageId, string recipientKey, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task CompleteAsync(Guid messageId, string recipientKey, NotificationGatewayResult result, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task MarkSkippedAsync(Guid messageId, string recipientKey, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> IsCompletedAsync(Guid messageId, string recipientKey, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task MarkRetryableFailureAsync(Guid messageId, string recipientKey, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
