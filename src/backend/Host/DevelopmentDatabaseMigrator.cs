using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TransportPlatform.Modules.CompaniesAgencies.Infrastructure.Persistence;
using TransportPlatform.Modules.IdentityAccess.Infrastructure.Persistence;
using TransportPlatform.Modules.Reservations.Infrastructure.Persistence;
using TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence;
using TransportPlatform.Modules.TransportScheduling.Infrastructure.Persistence;
using TransportPlatform.Modules.AuditNotifications.Infrastructure.Persistence;

namespace TransportPlatform.Host;

internal static class DevelopmentDatabaseMigrator
{
    public static async Task ApplyAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var companiesContext = scope.ServiceProvider.GetRequiredService<CompaniesAgenciesDbContext>();
        await PostgresAdvisoryLock.ExecuteAsync(companiesContext.Database.GetDbConnection(), async token =>
        {
            await companiesContext.Database.MigrateAsync(token);
            await scope.ServiceProvider.GetRequiredService<IdentityAccessDbContext>().Database.MigrateAsync(token);
            await scope.ServiceProvider.GetRequiredService<TransportSchedulingDbContext>().Database.MigrateAsync(token);
            await scope.ServiceProvider.GetRequiredService<ReservationsDbContext>().Database.MigrateAsync(token);
            await scope.ServiceProvider.GetRequiredService<SalesPaymentsDbContext>().Database.MigrateAsync(token);
            await scope.ServiceProvider.GetRequiredService<AuditNotificationsDbContext>().Database.MigrateAsync(token);
            await DevelopmentDataSeeder.SeedAsync(scope.ServiceProvider, token);
        }, cancellationToken);
    }
}
