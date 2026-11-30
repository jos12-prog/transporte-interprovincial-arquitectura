using Microsoft.Extensions.Logging;
using TransportPlatform.Modules.AuditNotifications.Application.Contracts;

namespace TransportPlatform.Modules.AuditNotifications.Infrastructure.WhatsApp;

public sealed class FakeNotificationGateway(ILogger<FakeNotificationGateway> logger) : INotificationGateway
{
    public Task<NotificationGatewayResult> SendTemplateAsync(NotificationTemplateRequest request,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Fake WhatsApp delivery accepted for recipient {MaskedPhone} and template {Template}",
            WhatsAppPrivacy.MaskPhone(request.RecipientE164), request.TemplateName);
        return Task.FromResult(new NotificationGatewayResult(true, false,
            $"wamid.fake.{Guid.NewGuid():N}"));
    }
}
