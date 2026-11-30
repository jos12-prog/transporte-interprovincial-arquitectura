using TransportPlatform.Modules.AuditNotifications.Application.Contracts;
using TransportPlatform.Modules.AuditNotifications.Application.UseCases;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class ProcessOnlineSaleConfirmedUseCaseTests
{
    [Fact]
    public async Task SendsSixParametersAndDeduplicatesByMessageAndRecipient()
    {
        var repository = new FakeDeliveryRepository();
        var gateway = new FakeGateway();
        var useCase = new ProcessOnlineSaleConfirmedUseCase(gateway, repository);
        var message = Message(consent: true, phone: "912345678");

        var first = await useCase.ExecuteAsync(message);
        var duplicate = await useCase.ExecuteAsync(message);

        Assert.Equal(NotificationProcessingResult.Sent, first);
        Assert.Equal(NotificationProcessingResult.Duplicate, duplicate);
        Assert.Single(gateway.Requests);
        Assert.Equal("51912345678", gateway.Requests[0].RecipientE164);
        Assert.Equal("pasaje_confirmado", gateway.Requests[0].TemplateName);
        Assert.Equal("es", gateway.Requests[0].Language);
        Assert.Equal(new[] { "Ana", "Ayacucho", "Huanta", "01/12/2026 07:00", "3, 12", "RA-V000001" },
            gateway.Requests[0].BodyParameters);
    }

    [Theory]
    [InlineData(false, "912345678")]
    [InlineData(true, null)]
    public async Task SkipsWhenThereIsNoConsentOrPhone(bool consent, string? phone)
    {
        var gateway = new FakeGateway();
        var useCase = new ProcessOnlineSaleConfirmedUseCase(gateway, new FakeDeliveryRepository());

        var result = await useCase.ExecuteAsync(Message(consent, phone));

        Assert.Equal(NotificationProcessingResult.Skipped, result);
        Assert.Empty(gateway.Requests);
    }

    [Theory]
    [InlineData(true, NotificationProcessingResult.RetryableFailure)]
    [InlineData(false, NotificationProcessingResult.Failed)]
    public async Task ClassifiesRetryableAndPermanentGatewayFailures(bool retryable,
        NotificationProcessingResult expected)
    {
        var gateway = new FakeGateway(new NotificationGatewayResult(false, retryable, null, "http_429"));
        var useCase = new ProcessOnlineSaleConfirmedUseCase(gateway, new FakeDeliveryRepository());

        var result = await useCase.ExecuteAsync(Message(consent: true, phone: "912345678"));

        Assert.Equal(expected, result);
    }

    private static OnlineSaleConfirmedNotification Message(bool consent, string? phone) =>
        new(Guid.NewGuid(), "RA-V000001", consent, consent ? "Ana" : null, consent ? phone : null,
            "Ayacucho", "Huanta", new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero), [12, 3]);

    private sealed class FakeGateway(NotificationGatewayResult? configuredResult = null) : INotificationGateway
    {
        public List<NotificationTemplateRequest> Requests { get; } = [];
        public Task<NotificationGatewayResult> SendTemplateAsync(NotificationTemplateRequest request,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult(configuredResult ?? new NotificationGatewayResult(true, false, "wamid.fake"));
        }
    }

    private sealed class FakeDeliveryRepository : INotificationDeliveryRepository
    {
        private readonly HashSet<(Guid Message, string Recipient)> _records = [];
        public Task<bool> TryBeginAsync(Guid messageId, string recipientKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(_records.Add((messageId, recipientKey)));
        public Task CompleteAsync(Guid messageId, string recipientKey, NotificationGatewayResult result,
            CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task MarkSkippedAsync(Guid messageId, string recipientKey, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> IsCompletedAsync(Guid messageId, string recipientKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(_records.Contains((messageId, recipientKey)));
        public Task MarkRetryableFailureAsync(Guid messageId, string recipientKey, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
