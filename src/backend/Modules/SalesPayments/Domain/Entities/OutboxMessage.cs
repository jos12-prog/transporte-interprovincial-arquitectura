namespace TransportPlatform.Modules.SalesPayments.Domain.Entities;

public sealed class OutboxMessage
{
    public Guid Id { get; private set; }
    public string EventType { get; private set; } = string.Empty;
    public string Payload { get; private set; } = string.Empty;
    public DateTimeOffset OccurredAtUtc { get; private set; }
    public DateTimeOffset? ProcessedAtUtc { get; private set; }

    private OutboxMessage()
    {
    }

    public OutboxMessage(Guid id, string eventType, string payload, DateTimeOffset occurredAtUtc)
    {
        if (id == Guid.Empty || string.IsNullOrWhiteSpace(eventType) || string.IsNullOrWhiteSpace(payload))
        {
            throw new ArgumentException("Outbox identifier, event type, and payload are required.");
        }

        Id = id;
        EventType = eventType.Trim();
        Payload = payload;
        OccurredAtUtc = occurredAtUtc.ToUniversalTime();
    }

    public void MarkProcessed(DateTimeOffset processedAtUtc)
    {
        if (ProcessedAtUtc is not null)
        {
            throw new InvalidOperationException("An outbox message can only be processed once.");
        }

        ProcessedAtUtc = processedAtUtc.ToUniversalTime();
    }
}
