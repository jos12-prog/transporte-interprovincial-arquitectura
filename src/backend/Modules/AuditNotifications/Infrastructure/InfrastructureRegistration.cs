using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TransportPlatform.Modules.AuditNotifications.Infrastructure.Persistence;
using TransportPlatform.Modules.AuditNotifications.Application.Contracts;
using TransportPlatform.Modules.AuditNotifications.Application.UseCases;
using TransportPlatform.Modules.AuditNotifications.Infrastructure.RabbitMq;
using TransportPlatform.Modules.AuditNotifications.Infrastructure.WhatsApp;

namespace TransportPlatform.Modules.AuditNotifications.Infrastructure;

/// <summary>Registers persistence for the AuditNotifications module.</summary>
public static class InfrastructureRegistration
{
    public static IServiceCollection AddAuditNotificationsInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration["POSTGRES_CONNECTION_STRING"]
            ?? "Host=postgres;Port=5432;Database=transport;Username=transport;Password=local-development-only";
        services.AddDbContext<AuditNotificationsDbContext>(options => options.UseNpgsql(connectionString, postgres =>
            postgres.MigrationsHistoryTable("__EFMigrationsHistory", "audit_notifications")));
        services.AddScoped<INotificationDeliveryRepository, EfNotificationDeliveryRepository>();

        var environment = configuration["ASPNETCORE_ENVIRONMENT"] ?? "Development";
        var provider = configuration["WHATSAPP_PROVIDER"] ?? (environment == "Production" ? string.Empty : "Fake");
        if (environment == "Production" && string.Equals(provider, "Fake", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("WHATSAPP_PROVIDER=Fake is not allowed in Production.");
        if (string.IsNullOrWhiteSpace(provider))
            throw new InvalidOperationException("WHATSAPP_PROVIDER must be configured in Production.");

        if (string.Equals(provider, "WhatsApp", StringComparison.OrdinalIgnoreCase))
        {
            var token = configuration["WHATSAPP_ACCESS_TOKEN"];
            var phoneId = configuration["WHATSAPP_PHONE_NUMBER_ID"];
            var businessId = configuration["WHATSAPP_BUSINESS_ACCOUNT_ID"];
            if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(phoneId) || string.IsNullOrWhiteSpace(businessId))
                throw new InvalidOperationException("WhatsApp provider configuration is incomplete.");
            var options = new WhatsAppOptions(token, phoneId, configuration["WHATSAPP_API_VERSION"] ?? "v27.0",
                configuration["WHATSAPP_TEMPLATE_NAME"] ?? "pasaje_confirmado",
                configuration["WHATSAPP_TEMPLATE_LANGUAGE"] ?? "es", businessId);
            services.AddSingleton(options);
            services.AddHttpClient<WhatsAppNotificationAdapter>(client =>
            {
                client.BaseAddress = new Uri("https://graph.facebook.com/");
                client.Timeout = TimeSpan.FromSeconds(10);
            });
            services.AddScoped<INotificationGateway>(providerServices =>
                providerServices.GetRequiredService<WhatsAppNotificationAdapter>());
        }
        else if (string.Equals(provider, "Fake", StringComparison.OrdinalIgnoreCase))
            services.AddScoped<INotificationGateway, FakeNotificationGateway>();
        else
            throw new InvalidOperationException("WHATSAPP_PROVIDER must be WhatsApp or Fake.");

        services.AddScoped<ProcessOnlineSaleConfirmedUseCase>(providerServices =>
            new ProcessOnlineSaleConfirmedUseCase(providerServices.GetRequiredService<INotificationGateway>(),
                providerServices.GetRequiredService<INotificationDeliveryRepository>(),
                configuration["WHATSAPP_TEMPLATE_NAME"] ?? "pasaje_confirmado",
                configuration["WHATSAPP_TEMPLATE_LANGUAGE"] ?? "es"));
        services.AddHostedService<RabbitMqNotificationConsumer>();
        return services;
    }
}
