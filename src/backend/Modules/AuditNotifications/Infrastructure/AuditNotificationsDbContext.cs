using Microsoft.EntityFrameworkCore;
using TransportPlatform.Modules.AuditNotifications.Domain.Entities;

namespace TransportPlatform.Modules.AuditNotifications.Infrastructure.Persistence;

/// <summary>EF Core context for the AuditNotifications module.</summary>
public sealed class AuditNotificationsDbContext : DbContext
{
    public DbSet<NotificationDelivery> NotificationDeliveries => Set<NotificationDelivery>();
    public AuditNotificationsDbContext(DbContextOptions<AuditNotificationsDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("audit_notifications");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AuditNotificationsDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
