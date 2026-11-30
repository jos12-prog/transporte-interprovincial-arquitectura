using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using TransportPlatform.Modules.AuditNotifications.Application.Contracts;

namespace TransportPlatform.Modules.AuditNotifications.Infrastructure.WhatsApp;

public sealed class WhatsAppNotificationAdapter(HttpClient httpClient, WhatsAppOptions options) : INotificationGateway
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<NotificationGatewayResult> SendTemplateAsync(NotificationTemplateRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.BodyParameters.Count != 6)
            throw new ArgumentException("The approved template requires exactly six body parameters.", nameof(request));
        if (string.IsNullOrWhiteSpace(options.AccessToken) || string.IsNullOrWhiteSpace(options.PhoneNumberId))
            throw new InvalidOperationException("WhatsApp provider configuration is incomplete.");

        var payload = new
        {
            messaging_product = "whatsapp",
            to = request.RecipientE164,
            type = "template",
            template = new
            {
                name = request.TemplateName,
                language = new { code = request.Language },
                components = new[]
                {
                    new { type = "body", parameters = request.BodyParameters.Select(value => new { type = "text", text = value }).ToArray() }
                }
            }
        };
        using var message = new HttpRequestMessage(HttpMethod.Post,
            $"{options.ApiVersion}/{options.PhoneNumberId}/messages");
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.AccessToken);
        message.Content = new StringContent(JsonSerializer.Serialize(payload, JsonOptions), Encoding.UTF8,
            "application/json");

        HttpResponseMessage response;
        try
        {
            response = await httpClient.SendAsync(message, cancellationToken);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new NotificationGatewayResult(false, true, null, "provider_timeout");
        }
        catch (HttpRequestException)
        {
            return new NotificationGatewayResult(false, true, null, "provider_network_error");
        }
        using (response)
        {
        if (response.IsSuccessStatusCode)
        {
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            var id = document.RootElement.GetProperty("messages")[0].GetProperty("id").GetString();
            return new NotificationGatewayResult(true, false, id);
        }

        var retryable = response.StatusCode == HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500;
        return new NotificationGatewayResult(false, retryable, null, $"http_{(int)response.StatusCode}");
        }
    }
}

public static class WhatsAppPrivacy
{
    public static string ToE164WithoutPlus(string peruvianNineDigitPhone)
    {
        if (peruvianNineDigitPhone.Length != 9 || peruvianNineDigitPhone[0] != '9' ||
            peruvianNineDigitPhone.Any(character => character is < '0' or > '9'))
            throw new ArgumentException("Peruvian mobile phone must contain nine digits and start with 9.",
                nameof(peruvianNineDigitPhone));
        return "51" + peruvianNineDigitPhone;
    }

    public static string MaskPhone(string phone) => phone.Length <= 3 ? "***" : "******" + phone[^3..];
}
