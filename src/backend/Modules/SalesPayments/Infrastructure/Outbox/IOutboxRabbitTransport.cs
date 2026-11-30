namespace TransportPlatform.Modules.SalesPayments.Infrastructure.Outbox;

public interface IOutboxRabbitTransport
{
    Task PublishConfirmedAsync(string exchange, string routingKey, Guid messageId, string eventType,
        string jsonPayload, CancellationToken cancellationToken);
}
