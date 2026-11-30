using TransportPlatform.Modules.SalesPayments.Domain.Entities;

namespace TransportPlatform.Modules.SalesPayments.Infrastructure.Outbox;

public sealed class RabbitMqOutboxEventPublisher(IOutboxRabbitTransport transport) : IOutboxEventPublisher
{
    public const string ExchangeName = "transport.events";

    public Task PublishAsync(Guid messageId, string eventType, string payload, CancellationToken cancellationToken)
    {
        if (messageId == Guid.Empty || string.IsNullOrWhiteSpace(eventType) || string.IsNullOrWhiteSpace(payload))
            throw new ArgumentException("Outbox message is incomplete.");
        return transport.PublishConfirmedAsync(ExchangeName, eventType, messageId, eventType, payload, cancellationToken);
    }
}
