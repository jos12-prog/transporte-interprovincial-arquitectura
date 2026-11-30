using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using TransportPlatform.Modules.AuditNotifications.Application.Contracts;

namespace TransportPlatform.Modules.AuditNotifications.Application.UseCases;

public sealed class ProcessOnlineSaleConfirmedUseCase(
    INotificationGateway gateway,
    INotificationDeliveryRepository deliveries,
    string templateName = "pasaje_confirmado",
    string language = "es")
{
    public async Task<NotificationProcessingResult> ExecuteAsync(OnlineSaleConfirmedNotification message,
        CancellationToken cancellationToken = default)
    {
        if (message.MessageId == Guid.Empty) throw new ArgumentException("MessageId is required.", nameof(message));
        var phone = message.ContactPhone;
        if (!message.WhatsappConsent || string.IsNullOrWhiteSpace(phone))
        {
            var key = RecipientKey(phone ?? "skipped");
            if (!await deliveries.TryBeginAsync(message.MessageId, key, cancellationToken))
                return NotificationProcessingResult.Duplicate;
            await deliveries.MarkSkippedAsync(message.MessageId, key, cancellationToken);
            return NotificationProcessingResult.Skipped;
        }

        if (phone.Length != 9 || phone[0] != '9' || phone.Any(character => character is < '0' or > '9'))
            throw new ArgumentException("The consented contact phone is invalid.", nameof(message));
        var recipientKey = RecipientKey("51" + phone);
        if (!await deliveries.TryBeginAsync(message.MessageId, recipientKey, cancellationToken))
            return NotificationProcessingResult.Duplicate;

        var limaTime = TimeZoneInfo.ConvertTime(message.DepartureAtUtc, GetLimaTimeZone());
        var parameters = new[]
        {
            message.PassengerFirstName?.Trim() ?? string.Empty,
            message.Origin,
            message.Destination,
            limaTime.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture),
            string.Join(", ", message.SeatNumbers.Order()),
            message.SaleCode
        };
        var result = await gateway.SendTemplateAsync(new NotificationTemplateRequest("51" + phone,
            templateName, language, parameters), cancellationToken);
        await deliveries.CompleteAsync(message.MessageId, recipientKey, result, cancellationToken);
        if (!result.Succeeded && result.Retryable)
            await deliveries.MarkRetryableFailureAsync(message.MessageId, recipientKey, cancellationToken);
        return result.Succeeded ? NotificationProcessingResult.Sent :
            result.Retryable ? NotificationProcessingResult.RetryableFailure : NotificationProcessingResult.Failed;
    }

    private static string RecipientKey(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static TimeZoneInfo GetLimaTimeZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("America/Lima"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time"); }
    }
}
