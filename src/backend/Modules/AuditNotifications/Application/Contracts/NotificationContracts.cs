namespace TransportPlatform.Modules.AuditNotifications.Application.Contracts;

public sealed record NotificationTemplateRequest(string RecipientE164, string TemplateName, string Language,
    IReadOnlyList<string> BodyParameters);

public sealed record NotificationGatewayResult(bool Succeeded, bool Retryable, string? ProviderMessageId,
    string? SafeErrorCode = null);

public sealed record OnlineSaleConfirmedNotification(Guid MessageId, string SaleCode,
    bool WhatsappConsent, string? PassengerFirstName, string? ContactPhone, string Origin, string Destination,
    DateTimeOffset DepartureAtUtc, IReadOnlyList<int> SeatNumbers);

public enum NotificationProcessingResult { Sent, Failed, RetryableFailure, Skipped, Duplicate }
