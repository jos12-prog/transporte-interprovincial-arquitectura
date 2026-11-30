using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TransportPlatform.Modules.AuditNotifications.Infrastructure.Persistence;

public sealed class AuditNotificationsDesignTimeFactory : IDesignTimeDbContextFactory<AuditNotificationsDbContext>
{
    public AuditNotificationsDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("POSTGRES_CONNECTION_STRING")
            ?? "Host=localhost;Port=5432;Database=transport;Username=design_time";
        var options = new DbContextOptionsBuilder<AuditNotificationsDbContext>()
            .UseNpgsql(connectionString, postgres => postgres.MigrationsHistoryTable("__EFMigrationsHistory", "audit_notifications"))
            .Options;
        return new AuditNotificationsDbContext(options);
    }
}
