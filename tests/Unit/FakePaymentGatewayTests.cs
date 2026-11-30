using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Infrastructure.MercadoPago;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class FakePaymentGatewayTests
{
    [Fact]
    public async Task MapsConfiguredFakeTokensToApprovedRejectedAndErrorOrders()
    {
        var gateway = new FakePaymentGateway();
        var approved = await gateway.CreateChargeAsync(Command(FakePaymentGateway.ApproveToken));
        var rejected = await gateway.CreateChargeAsync(Command(FakePaymentGateway.DeclineToken));
        var errored = await gateway.CreateChargeAsync(Command(FakePaymentGateway.ErrorToken));

        Assert.Equal(PaymentProviderOutcome.Approved, approved.Outcome);
        Assert.StartsWith("ord_test_", approved.OrderId, StringComparison.Ordinal);
        Assert.StartsWith("pay_test_", approved.PaymentId, StringComparison.Ordinal);
        Assert.Equal(PaymentProviderOutcome.Rejected, rejected.Outcome);
        Assert.Equal(PaymentProviderOutcome.Error, errored.Outcome);
        Assert.Null(errored.OrderId);
        Assert.Equal(approved, await gateway.GetOrderAsync(approved.OrderId!));

        await gateway.RefundAsync(new ProviderRefund(Guid.NewGuid(), approved.OrderId!, 10.00m, "solicitud_comprador"));
        Assert.True(gateway.WasRefunded(approved.OrderId!));
    }

    [Fact]
    public void DefaultsToFakeInDevelopmentAndInCi()
    {
        using var development = Register(("ASPNETCORE_ENVIRONMENT", "Development"));
        using var ci = Register(("CI", "true"));
        Assert.IsType<FakePaymentGateway>(development.GetRequiredService<IPaymentGateway>());
        Assert.IsType<FakePaymentGateway>(ci.GetRequiredService<IPaymentGateway>());
    }

    [Fact]
    public void ExplicitFakeProviderIsRejectedInProduction()
    {
        var services = new ServiceCollection();
        Assert.Throws<InvalidOperationException>(() => services.AddPaymentGateway(Configuration(
            ("ASPNETCORE_ENVIRONMENT", "Production"), ("Payments:Provider", "Fake"))));
    }

    [Fact]
    public void UnknownProviderIsRejectedDuringRegistration()
    {
        var services = new ServiceCollection();
        Assert.Throws<InvalidOperationException>(() => services.AddPaymentGateway(Configuration(
            ("ASPNETCORE_ENVIRONMENT", "Development"), ("Payments:Provider", "Unknown"))));
    }

    [Fact]
    public void MercadoPagoKeysProviderAndBaseUrlCanBeProvidedThroughEnvironmentNames()
    {
        var services = new ServiceCollection();
        services.AddPaymentGateway(Configuration(
            ("ASPNETCORE_ENVIRONMENT", "Development"),
            ("PAYMENTS_PROVIDER", "MercadoPago"),
            ("MERCADOPAGO_PUBLIC_KEY", "APP_USR-test-public"),
            ("MERCADOPAGO_ACCESS_TOKEN", "server-only-test-token"),
            ("MERCADOPAGO_WEBHOOK_SECRET", "test-secret"),
            ("MERCADOPAGO_BASE_URL", "https://api.mercadopago.example/")));
        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<MercadoPagoPaymentOptions>>().Value;
        Assert.Equal("APP_USR-test-public", options.PublicKey);
        Assert.Equal("server-only-test-token", options.AccessToken);
        Assert.Equal("test-secret", options.WebhookSecret);
        Assert.Equal("https://api.mercadopago.example/", options.BaseUrl);
    }

    private static CreateChargeCommand Command(string token) => new(Guid.NewGuid(), Guid.NewGuid(), token,
        10.00m, "passenger@example.test", "Compra de prueba");

    private static ServiceProvider Register(params (string Key, string Value)[] values)
    {
        var services = new ServiceCollection();
        services.AddPaymentGateway(Configuration(values));
        return services.BuildServiceProvider();
    }

    private static IConfiguration Configuration(params (string Key, string Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.ToDictionary(item => item.Key, item => (string?)item.Value)).Build();
}
