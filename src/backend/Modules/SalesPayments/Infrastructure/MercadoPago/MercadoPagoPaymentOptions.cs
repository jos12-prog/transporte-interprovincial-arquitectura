namespace TransportPlatform.Modules.SalesPayments.Infrastructure.MercadoPago;

public sealed class MercadoPagoPaymentOptions
{
    public const string SectionName = "Payments:MercadoPago";
    public string PublicKey { get; set; } = string.Empty;
    public string AccessToken { get; set; } = string.Empty;
    public string WebhookSecret { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://api.mercadopago.com/";
}
