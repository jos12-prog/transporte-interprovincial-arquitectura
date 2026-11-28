using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence;

public sealed class SalesPaymentsDesignTimeFactory : IDesignTimeDbContextFactory<SalesPaymentsDbContext>
{
    public SalesPaymentsDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("POSTGRES_CONNECTION_STRING")
            ?? "Host=localhost;Port=5432;Database=transport;Username=design_time";
        var options = new DbContextOptionsBuilder<SalesPaymentsDbContext>()
            .UseNpgsql(connectionString, postgres => postgres.MigrationsHistoryTable("__EFMigrationsHistory", "sales_payments"))
            .Options;
        return new SalesPaymentsDbContext(options);
    }
}
