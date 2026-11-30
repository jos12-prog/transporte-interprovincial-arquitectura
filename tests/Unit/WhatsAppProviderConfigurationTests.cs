using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TransportPlatform.Modules.AuditNotifications.Application.Contracts;
using TransportPlatform.Modules.AuditNotifications.Infrastructure;
using TransportPlatform.Modules.AuditNotifications.Infrastructure.WhatsApp;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class WhatsAppProviderConfigurationTests
{
    [Fact]
    public void DevelopmentDefaultsToFakeProvider()
    {
        var services = CreateServices(new Dictionary<string, string?> { ["ASPNETCORE_ENVIRONMENT"] = "Development" });
        using var provider = services.BuildServiceProvider();
        Assert.IsType<FakeNotificationGateway>(provider.GetRequiredService<INotificationGateway>());
    }

    [Fact]
    public void ProductionRejectsFakeProvider()
    {
        Assert.Throws<InvalidOperationException>(() => CreateServices(new Dictionary<string, string?>
        {
            ["ASPNETCORE_ENVIRONMENT"] = "Production", ["WHATSAPP_PROVIDER"] = "Fake"
        }));
    }

    [Fact]
    public void WhatsAppProviderRequiresAllCredentialFields()
    {
        Assert.Throws<InvalidOperationException>(() => CreateServices(new Dictionary<string, string?>
        {
            ["WHATSAPP_PROVIDER"] = "WhatsApp", ["WHATSAPP_ACCESS_TOKEN"] = "test-token",
            ["WHATSAPP_PHONE_NUMBER_ID"] = "test-phone"
        }));
    }

    [Fact]
    public void WhatsAppProviderIsRegisteredWhenConfigurationIsComplete()
    {
        var services = CreateServices(new Dictionary<string, string?>
        {
            ["WHATSAPP_PROVIDER"] = "WhatsApp", ["WHATSAPP_ACCESS_TOKEN"] = "test-token",
            ["WHATSAPP_PHONE_NUMBER_ID"] = "test-phone", ["WHATSAPP_BUSINESS_ACCOUNT_ID"] = "test-business"
        });
        using var provider = services.BuildServiceProvider();
        Assert.IsType<WhatsAppNotificationAdapter>(provider.GetRequiredService<INotificationGateway>());
    }

    private static ServiceCollection CreateServices(IDictionary<string, string?> values)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuditNotificationsInfrastructure(configuration);
        return services;
    }
}
