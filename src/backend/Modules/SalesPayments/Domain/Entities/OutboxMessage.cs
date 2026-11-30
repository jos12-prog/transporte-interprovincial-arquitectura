namespace TransportPlatform.Modules.SalesPayments.Domain.Entities;

public sealed class OutboxMessage
{
    public Guid Id { get; private set; }
    public string EventType { get; private set; } = string.Empty;
    public string Payload { get; private set; } = string.Empty;
    public DateTimeOffset OccurredAtUtc { get; private set; }
    public DateTimeOffset? ProcessedAtUtc { get; private set; }
    public int AttemptCount { get; private set; }
    public DateTimeOffset? NextAttemptAtUtc { get; private set; }
    public string? LastError { get; private set; }
    public DateTimeOffset? DeadLetteredAtUtc { get; private set; }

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
        NextAttemptAtUtc = null;
        LastError = null;
    }

    public void MarkPublishFailure(DateTimeOffset nowUtc, string safeError, int maxAttempts = 8)
    {
        if (ProcessedAtUtc is not null || DeadLetteredAtUtc is not null)
            throw new InvalidOperationException("A completed outbox message cannot be retried.");
        if (string.IsNullOrWhiteSpace(safeError) || maxAttempts < 1)
            throw new ArgumentException("Retry state is invalid.");
        AttemptCount++;
        LastError = safeError.Trim()[..Math.Min(200, safeError.Trim().Length)];
        var now = nowUtc.ToUniversalTime();
        if (AttemptCount >= maxAttempts)
        {
            DeadLetteredAtUtc = now;
            NextAttemptAtUtc = null;
            return;
        }
        var delaySeconds = Math.Min(900, Math.Pow(2, Math.Min(AttemptCount, 10)));
        NextAttemptAtUtc = now.AddSeconds(delaySeconds);
    }
}
