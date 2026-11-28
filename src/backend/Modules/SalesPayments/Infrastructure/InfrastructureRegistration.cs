using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Infrastructure.Pdf;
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
        services.AddSingleton<ITicketPdfGenerator, QuestTicketPdfGenerator>();
        return services;
    }
}
