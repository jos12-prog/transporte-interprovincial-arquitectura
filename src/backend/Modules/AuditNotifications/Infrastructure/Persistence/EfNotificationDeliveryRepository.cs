using Microsoft.EntityFrameworkCore;
using TransportPlatform.Modules.AuditNotifications.Application.Contracts;
using TransportPlatform.Modules.AuditNotifications.Domain.Entities;
using TransportPlatform.Modules.AuditNotifications.Domain.Enums;

namespace TransportPlatform.Modules.AuditNotifications.Infrastructure.Persistence;

public sealed class EfNotificationDeliveryRepository(AuditNotificationsDbContext db) : INotificationDeliveryRepository
{
    public async Task<bool> TryBeginAsync(Guid messageId, string recipientKey, CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        var inserted = await db.Database.ExecuteSqlInterpolatedAsync($$"""
            INSERT INTO audit_notifications.notification_deliveries
                (id, message_id, recipient_key, status, created_at_utc, updated_at_utc, attempt_count)
            VALUES ({{Guid.NewGuid()}}, {{messageId}}, {{recipientKey}}, 'Processing', {{now}}, {{now}}, 0)
            ON CONFLICT (message_id, recipient_key) DO NOTHING
            """, cancellationToken);
        if (inserted == 1) return true;

        return await db.Database.ExecuteSqlInterpolatedAsync($$"""
            UPDATE audit_notifications.notification_deliveries
            SET status = 'Processing', last_error = NULL, updated_at_utc = {{now}}
            WHERE message_id = {{messageId}} AND recipient_key = {{recipientKey}}
              AND ((status = 'Failed' AND last_error = 'retryable_provider_failure')
                OR (status = 'Processing' AND updated_at_utc < {{now.AddSeconds(-30)}}))
            """, cancellationToken) == 1;
    }

    public async Task CompleteAsync(Guid messageId, string recipientKey, NotificationGatewayResult result,
        CancellationToken cancellationToken = default)
    {
        var row = await FindProcessingAsync(messageId, recipientKey, cancellationToken);
        if (result.Succeeded)
            row.MarkSent(result.ProviderMessageId ?? "accepted", DateTimeOffset.UtcNow);
        else
            row.MarkFailed(result.SafeErrorCode ?? "provider_rejected", DateTimeOffset.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkRetryableFailureAsync(Guid messageId, string recipientKey, CancellationToken cancellationToken = default)
    {
        var row = await db.NotificationDeliveries.SingleAsync(item => item.MessageId == messageId &&
            item.RecipientKey == recipientKey, cancellationToken);
        row.MarkRetryable(DateTimeOffset.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkSkippedAsync(Guid messageId, string recipientKey, CancellationToken cancellationToken = default)
    {
        var row = await FindProcessingAsync(messageId, recipientKey, cancellationToken);
        row.MarkSkipped(DateTimeOffset.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<bool> IsCompletedAsync(Guid messageId, string recipientKey, CancellationToken cancellationToken = default) =>
        db.NotificationDeliveries.AnyAsync(item => item.MessageId == messageId && item.RecipientKey == recipientKey &&
            (item.Status == NotificationDeliveryStatus.Sent || item.Status == NotificationDeliveryStatus.Skipped), cancellationToken);

    private Task<NotificationDelivery> FindProcessingAsync(Guid messageId, string recipientKey, CancellationToken cancellationToken) =>
        db.NotificationDeliveries.SingleAsync(item => item.MessageId == messageId && item.RecipientKey == recipientKey &&
            item.Status == NotificationDeliveryStatus.Processing, cancellationToken);
}
