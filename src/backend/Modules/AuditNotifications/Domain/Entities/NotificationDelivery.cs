using TransportPlatform.Modules.AuditNotifications.Domain.Enums;

namespace TransportPlatform.Modules.AuditNotifications.Domain.Entities;

public sealed class NotificationDelivery
{
    public Guid Id { get; private set; }
    public Guid MessageId { get; private set; }
    public string RecipientKey { get; private set; } = string.Empty;
    public NotificationDeliveryStatus Status { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public string? MetaMessageId { get; private set; }
    public string? LastError { get; private set; }
    public int AttemptCount { get; private set; }

    private NotificationDelivery() { }

    public NotificationDelivery(Guid messageId, string recipientKey, DateTimeOffset nowUtc)
    {
        if (messageId == Guid.Empty || string.IsNullOrWhiteSpace(recipientKey))
            throw new ArgumentException("Message and recipient identifiers are required.");
        Id = Guid.NewGuid();
        MessageId = messageId;
        RecipientKey = recipientKey.Trim();
        Status = NotificationDeliveryStatus.Processing;
        CreatedAtUtc = nowUtc.ToUniversalTime();
        UpdatedAtUtc = CreatedAtUtc;
    }

    public void MarkSent(string metaMessageId, DateTimeOffset nowUtc)
    {
        EnsureProcessing();
        if (string.IsNullOrWhiteSpace(metaMessageId))
            throw new ArgumentException("Meta message identifier is required.", nameof(metaMessageId));
        Status = NotificationDeliveryStatus.Sent;
        AttemptCount++;
        MetaMessageId = metaMessageId.Trim();
        UpdatedAtUtc = nowUtc.ToUniversalTime();
    }

    public void MarkFailed(string safeError, DateTimeOffset nowUtc)
    {
        EnsureProcessing();
        if (string.IsNullOrWhiteSpace(safeError))
            throw new ArgumentException("A sanitized error is required.", nameof(safeError));
        Status = NotificationDeliveryStatus.Failed;
        AttemptCount++;
        LastError = safeError.Trim()[..Math.Min(500, safeError.Trim().Length)];
        UpdatedAtUtc = nowUtc.ToUniversalTime();
    }

    public void MarkSkipped(DateTimeOffset nowUtc)
    {
        EnsureProcessing();
        Status = NotificationDeliveryStatus.Skipped;
        UpdatedAtUtc = nowUtc.ToUniversalTime();
    }

    public void Retry(DateTimeOffset nowUtc)
    {
        if (Status != NotificationDeliveryStatus.Failed || LastError != "retryable_provider_failure")
            throw new InvalidOperationException("Only retryable deliveries can be retried.");
        Status = NotificationDeliveryStatus.Processing;
        LastError = null;
        UpdatedAtUtc = nowUtc.ToUniversalTime();
    }

    public void MarkRetryable(DateTimeOffset nowUtc)
    {
        if (Status != NotificationDeliveryStatus.Failed)
            throw new InvalidOperationException("Only a failed delivery can be scheduled for retry.");
        LastError = "retryable_provider_failure";
        UpdatedAtUtc = nowUtc.ToUniversalTime();
    }

    private void EnsureProcessing()
    {
        if (Status != NotificationDeliveryStatus.Processing)
            throw new InvalidOperationException($"Delivery cannot transition from {Status}.");
    }
}
