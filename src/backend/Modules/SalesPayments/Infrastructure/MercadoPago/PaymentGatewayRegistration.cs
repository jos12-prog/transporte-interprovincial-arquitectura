using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;

namespace TransportPlatform.Modules.SalesPayments.Infrastructure.MercadoPago;

public static class PaymentGatewayRegistration
{
    public static IServiceCollection AddPaymentGateway(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        services.Configure<MercadoPagoPaymentOptions>(configuration.GetSection(MercadoPagoPaymentOptions.SectionName));
        services.PostConfigure<MercadoPagoPaymentOptions>(options =>
        {
            options.PublicKey = configuration["MERCADOPAGO_PUBLIC_KEY"] ?? options.PublicKey;
            options.AccessToken = configuration["MERCADOPAGO_ACCESS_TOKEN"] ?? options.AccessToken;
            options.WebhookSecret = configuration["MERCADOPAGO_WEBHOOK_SECRET"] ?? options.WebhookSecret;
            options.BaseUrl = configuration["MERCADOPAGO_BASE_URL"] ?? options.BaseUrl;
        });
        var provider = (configuration["PAYMENTS_PROVIDER"] ?? configuration["Payments:Provider"])?.Trim();
        var environment = configuration["ASPNETCORE_ENVIRONMENT"] ?? configuration["DOTNET_ENVIRONMENT"];
        var isDevelopmentOrCi = string.Equals(environment, "Development", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(environment, "CI", StringComparison.OrdinalIgnoreCase) || IsTrue(configuration["CI"]);
        if (string.IsNullOrWhiteSpace(provider)) provider = isDevelopmentOrCi ? "Fake" : "MercadoPago";

        if (string.Equals(provider, "Fake", StringComparison.OrdinalIgnoreCase))
        {
            if (string.Equals(environment, "Production", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Payments:Provider=Fake is not allowed in Production.");
            services.AddSingleton<FakePaymentGateway>();
            services.AddSingleton<IPaymentGateway>(providerServices => providerServices.GetRequiredService<FakePaymentGateway>());
            return services;
        }

        if (!string.Equals(provider, "MercadoPago", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Payments:Provider must be MercadoPago or Fake.");

        services.AddHttpClient<IPaymentGateway, MercadoPagoPaymentAdapter>((providerServices, client) =>
        {
            var options = providerServices.GetRequiredService<IOptions<MercadoPagoPaymentOptions>>().Value;
            if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var baseAddress) || baseAddress.Scheme != Uri.UriSchemeHttps)
                throw new InvalidOperationException("Payments:MercadoPago:BaseUrl must be an absolute HTTPS URL.");
            client.BaseAddress = baseAddress;
        });
        return services;
    }

    private static bool IsTrue(string? value) => bool.TryParse(value, out var isTrue) && isTrue;
}
