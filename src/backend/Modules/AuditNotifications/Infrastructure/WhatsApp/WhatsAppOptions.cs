namespace TransportPlatform.Modules.AuditNotifications.Infrastructure.WhatsApp;

public sealed record WhatsAppOptions(string AccessToken, string PhoneNumberId, string ApiVersion = "v27.0",
    string TemplateName = "pasaje_confirmado", string TemplateLanguage = "es", string BusinessAccountId = "");
