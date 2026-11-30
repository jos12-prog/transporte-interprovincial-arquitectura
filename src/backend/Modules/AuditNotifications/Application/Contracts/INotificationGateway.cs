namespace TransportPlatform.Modules.AuditNotifications.Application.Contracts;

public interface INotificationGateway
{
    Task<NotificationGatewayResult> SendTemplateAsync(NotificationTemplateRequest request,
        CancellationToken cancellationToken = default);
}
