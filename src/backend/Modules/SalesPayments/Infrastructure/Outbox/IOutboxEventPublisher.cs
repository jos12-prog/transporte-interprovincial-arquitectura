namespace TransportPlatform.Modules.SalesPayments.Infrastructure.Outbox;

public interface IOutboxEventPublisher
{
    Task PublishAsync(Guid messageId, string eventType, string payload, CancellationToken cancellationToken);
}
