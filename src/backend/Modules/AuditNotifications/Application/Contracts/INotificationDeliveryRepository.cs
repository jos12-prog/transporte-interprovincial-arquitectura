namespace TransportPlatform.Modules.AuditNotifications.Application.Contracts;

public interface INotificationDeliveryRepository
{
    Task<bool> TryBeginAsync(Guid messageId, string recipientKey, CancellationToken cancellationToken = default);
    Task CompleteAsync(Guid messageId, string recipientKey, NotificationGatewayResult result,
        CancellationToken cancellationToken = default);
    Task MarkSkippedAsync(Guid messageId, string recipientKey, CancellationToken cancellationToken = default);
    Task<bool> IsCompletedAsync(Guid messageId, string recipientKey, CancellationToken cancellationToken = default);
    Task MarkRetryableFailureAsync(Guid messageId, string recipientKey, CancellationToken cancellationToken = default);
}
