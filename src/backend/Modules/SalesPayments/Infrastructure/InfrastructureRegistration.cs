using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Infrastructure.Pdf;
using TransportPlatform.Modules.SalesPayments.Application.UseCases;
using TransportPlatform.Modules.SalesPayments.Infrastructure.MercadoPago;
using TransportPlatform.Modules.SalesPayments.Infrastructure.Outbox;
using TransportPlatform.Shared.Contracts.Modules;
using QuestPDF.Infrastructure;

namespace TransportPlatform.Modules.SalesPayments.Infrastructure;

/// <summary>Registers persistence for the SalesPayments module.</summary>
public static class InfrastructureRegistration
{
    public static IServiceCollection AddSalesPaymentsInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var connectionString = configuration["POSTGRES_CONNECTION_STRING"]
            ?? "Host=postgres;Port=5432;Database=transport;Username=transport;Password=local-development-only";
        services.AddDbContext<SalesPaymentsDbContext>(options => options.UseNpgsql(connectionString, postgres =>
            postgres.MigrationsHistoryTable("__EFMigrationsHistory", "sales_payments")));
        services.AddSingleton<IOutboxRabbitTransport, RabbitMqOutboxTransport>();
        services.AddSingleton<IOutboxEventPublisher, RabbitMqOutboxEventPublisher>();
        services.AddHostedService<OutboxDispatchWorker>();
        services.AddScoped<IOnlinePaymentAttemptRepository, EfOnlinePaymentAttemptRepository>();
        services.AddScoped<IDigitalTicketPdfReadRepository, EfDigitalTicketPdfReadRepository>();
        services.AddScoped<IOnlinePaymentReservationStatusApi, SalesPaymentsOnlinePaymentReservationStatusApi>();
        services.AddPaymentGateway(configuration);
        services.AddSingleton<ITicketPdfGenerator, QuestTicketPdfGenerator>();
        services.AddScoped<StartOnlinePaymentUseCase>();
        services.AddScoped<ReconcileOnlinePaymentUseCase>();
        services.AddScoped<ReconcileMercadoPagoWebhookUseCase>();
        services.AddScoped<RefundLateOnlinePaymentUseCase>();
        services.AddScoped<GetPassengerReservationsUseCase>();
        services.AddScoped<GetDigitalTicketPdfUseCase>();
        services.AddScoped<GetReservationTicketsPdfUseCase>();
        return services;
    }
}
