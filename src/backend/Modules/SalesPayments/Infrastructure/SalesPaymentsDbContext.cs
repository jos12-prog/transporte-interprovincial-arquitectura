using Microsoft.EntityFrameworkCore;
using TransportPlatform.Modules.SalesPayments.Domain.Entities;

namespace TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence;

/// <summary>EF Core context for the SalesPayments module.</summary>
public sealed class SalesPaymentsDbContext : DbContext
{
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public SalesPaymentsDbContext(DbContextOptions<SalesPaymentsDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("sales_payments");
        modelBuilder.HasSequence<long>("sale_code_seq", "sales_payments").StartsAt(1).IncrementsBy(1);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SalesPaymentsDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
