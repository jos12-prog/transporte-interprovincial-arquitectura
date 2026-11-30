using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;

namespace TransportPlatform.Modules.SalesPayments.Infrastructure.MercadoPago;

public sealed class MercadoPagoPaymentAdapter : IPaymentGateway
{
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(15);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _httpClient;
    private readonly string _accessToken;

    public MercadoPagoPaymentAdapter(HttpClient httpClient, IOptions<MercadoPagoPaymentOptions> options)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        ArgumentNullException.ThrowIfNull(options);
        _accessToken = options.Value.AccessToken?.Trim() ?? string.Empty;
        _httpClient.Timeout = RequestTimeout;
    }

    public async Task<ProviderCharge> CreateChargeAsync(CreateChargeCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.PaymentId == Guid.Empty || command.ReservationId == Guid.Empty || command.Amount <= 0 ||
            decimal.Round(command.Amount, 2) != command.Amount || string.IsNullOrWhiteSpace(command.Token) ||
            string.IsNullOrWhiteSpace(command.Email) || string.IsNullOrWhiteSpace(command.PaymentMethodId) || command.Installments != 1)
            throw new ArgumentException("Payment, reservation, token, email and a positive PEN amount are required.", nameof(command));

        var amount = command.Amount.ToString("0.00", CultureInfo.InvariantCulture);
        var payload = JsonSerializer.Serialize(new
        {
            type = "online",
            processing_mode = "automatic",
            capture_mode = "automatic",
            external_reference = command.PaymentId.ToString("D"),
            total_amount = amount,
            payer = new
            {
                email = command.Email.Trim(),
                identification = string.IsNullOrWhiteSpace(command.IdentificationType) || string.IsNullOrWhiteSpace(command.IdentificationNumber)
                    ? null
                    : new { type = command.IdentificationType.Trim(), number = command.IdentificationNumber.Trim() }
            },
            transactions = new
            {
                payments = new[]
                {
                    new
                    {
                        amount,
                        payment_method = new
                        {
                            id = command.PaymentMethodId.Trim(),
                            type = "credit_card",
                            token = command.Token.Trim(),
                            installments = command.Installments
                        }
                    }
                }
            }
        }, JsonOptions);

        using var request = CreateRequest(HttpMethod.Post, "v1/orders", payload,
            $"online-payment-{command.PaymentId:N}-create");
        using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode) return MapHttpFailure(response.StatusCode, body);
        return ParseOrder(body);
    }

    public async Task<ProviderCharge?> GetOrderAsync(string orderId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(orderId)) throw new ArgumentException("An order identifier is required.", nameof(orderId));
        using var request = CreateRequest(HttpMethod.Get, $"v1/orders/{Uri.EscapeDataString(orderId.Trim())}");
        using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        if (!response.IsSuccessStatusCode) return MapHttpFailure(response.StatusCode, body);
        return ParseOrder(body);
    }

    public async Task<ProviderCharge?> SearchOrderAsync(Guid paymentId, DateTimeOffset createdAtUtc,
        CancellationToken cancellationToken = default)
    {
        if (paymentId == Guid.Empty) throw new ArgumentException("A local payment identifier is required.", nameof(paymentId));
        var begin = createdAtUtc.ToUniversalTime().AddMinutes(-1).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        var end = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        var query = $"v1/orders?begin_date={Uri.EscapeDataString(begin)}&end_date={Uri.EscapeDataString(end)}&external_reference={Uri.EscapeDataString(paymentId.ToString("D"))}&type=online&page=1&page_size=2";
        using var request = CreateRequest(HttpMethod.Get, query);
        using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException("No se pudo buscar la orden en Mercado Pago.", null, response.StatusCode);
        using var document = JsonDocument.Parse(body);
        if (!document.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array || data.GetArrayLength() == 0)
            return null;
        var order = ParseOrder(data[0].GetRawText());
        var externalReference = ReadString(data[0], "external_reference");
        return string.Equals(externalReference, paymentId.ToString("D"), StringComparison.OrdinalIgnoreCase) ? order : null;
    }

    public async Task RefundAsync(ProviderRefund refund, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(refund);
        if (refund.PaymentId == Guid.Empty || string.IsNullOrWhiteSpace(refund.OrderId) || refund.Amount <= 0 ||
            decimal.Round(refund.Amount, 2) != refund.Amount || string.IsNullOrWhiteSpace(refund.Reason))
            throw new ArgumentException("Payment, order, positive PEN amount and refund reason are required.", nameof(refund));

        using var request = CreateRequest(HttpMethod.Post,
            $"v1/orders/{Uri.EscapeDataString(refund.OrderId.Trim())}/refund", "{}",
            $"online-payment-{refund.PaymentId:N}-refund");
        using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException("Mercado Pago no aceptó el reembolso.", null, response.StatusCode);
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path, string? body = null, string? idempotencyKey = null)
    {
        if (string.IsNullOrWhiteSpace(_accessToken))
            throw new InvalidOperationException("Payments:MercadoPago:AccessToken is not configured.");
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
        if (idempotencyKey is not null) request.Headers.TryAddWithoutValidation("X-Idempotency-Key", idempotencyKey);
        if (body is not null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        return request;
    }

    private static ProviderCharge ParseOrder(string body)
    {
        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        var orderId = ReadString(root, "id");
        var orderStatus = ReadString(root, "status");
        string? paymentId = null;
        string? paymentStatus = null;
        string? statusDetail = null;
        if (root.TryGetProperty("transactions", out var transactions) && transactions.TryGetProperty("payments", out var payments) &&
            payments.ValueKind == JsonValueKind.Array && payments.GetArrayLength() > 0)
        {
            var payment = payments[0];
            paymentId = ReadString(payment, "id");
            paymentStatus = ReadString(payment, "status");
            statusDetail = ReadString(payment, "status_detail");
        }
        var outcome = MapOutcome(paymentStatus ?? orderStatus, statusDetail);
        return new ProviderCharge(orderId, paymentId, outcome,
            outcome == PaymentProviderOutcome.Rejected ? "La tarjeta fue rechazada." : null);
    }

    private static ProviderCharge MapHttpFailure(HttpStatusCode statusCode, string body)
    {
        var outcome = (int)statusCode is >= 400 and < 500 ? PaymentProviderOutcome.Rejected : PaymentProviderOutcome.Error;
        return new ProviderCharge(ReadStringFromBody(body, "id"), ReadPaymentIdFromBody(body), outcome,
            outcome == PaymentProviderOutcome.Rejected ? "Mercado Pago rechazó el pago." : "Mercado Pago no está disponible.");
    }

    private static PaymentProviderOutcome MapOutcome(string? status, string? detail) =>
        status?.ToLowerInvariant() switch
        {
            "processed" or "accredited" => PaymentProviderOutcome.Approved,
            "processing" or "in_process" or "pending" => PaymentProviderOutcome.Pending,
            "action_required" or "waiting_payment" or "waiting_capture" => PaymentProviderOutcome.Pending,
            "failed" => PaymentProviderOutcome.Rejected,
            "canceled" or "refunded" => PaymentProviderOutcome.Error,
            _ => PaymentProviderOutcome.Pending
        };

    private static string? ReadPaymentIdFromBody(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.TryGetProperty("transactions", out var transactions) && transactions.TryGetProperty("payments", out var payments) &&
                payments.ValueKind == JsonValueKind.Array && payments.GetArrayLength() > 0)
                return ReadString(payments[0], "id");
        }
        catch (JsonException) { }
        return null;
    }

    private static string? ReadStringFromBody(string body, string propertyName)
    {
        try { using var document = JsonDocument.Parse(body); return ReadString(document.RootElement, propertyName); }
        catch (JsonException) { return null; }
    }

    private static string? ReadString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
