using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TransportPlatform.Modules.SalesPayments.Domain.Entities;

namespace TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence.Configurations;

public sealed class SaleConfiguration : IEntityTypeConfiguration<Sale>
{
    public void Configure(EntityTypeBuilder<Sale> builder)
    {
        builder.ToTable("sales");
        builder.HasKey(sale => sale.Id);
        builder.Property(sale => sale.Id).HasColumnName("id");
        builder.Property(sale => sale.Code).HasColumnName("sale_code").HasMaxLength(40)
            .HasDefaultValueSql("'RA-V' || lpad(nextval('sales_payments.sale_code_seq')::text, 6, '0')").IsRequired();
        builder.HasIndex(sale => sale.Code).IsUnique().HasDatabaseName("UX_sales_sale_code");
        builder.Property(sale => sale.CompanyId).HasColumnName("company_id").IsRequired();
        builder.Property(sale => sale.AgencyId).HasColumnName("agency_id").IsRequired();
        builder.Property(sale => sale.TripId).HasColumnName("trip_id").IsRequired();
        builder.Property(sale => sale.AgentUserId).HasColumnName("agent_user_id");
        builder.Property(sale => sale.PassengerUserId).HasColumnName("passenger_user_id");
        builder.Property(sale => sale.Channel).HasColumnName("channel").HasConversion<string>().HasMaxLength(16)
            .HasDefaultValue(TransportPlatform.Modules.SalesPayments.Domain.Enums.SaleChannel.Counter).IsRequired();
        builder.Property(sale => sale.ReservationId).HasColumnName("reservation_id").IsRequired();
        builder.Property(sale => sale.ClientRequestId).HasColumnName("client_request_id").IsRequired();
        builder.Property(sale => sale.SeatCount).HasColumnName("seat_count").IsRequired();
        builder.Property(sale => sale.UnitPrice).HasColumnName("unit_price").HasPrecision(12, 2).IsRequired();
        builder.Property(sale => sale.TotalAmount).HasColumnName("total_amount").HasPrecision(12, 2).IsRequired();
        builder.Property(sale => sale.Currency).HasColumnName("currency").HasMaxLength(3).IsRequired();
        builder.Property(sale => sale.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(sale => sale.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.HasIndex(sale => new { sale.AgencyId, sale.ClientRequestId }).IsUnique().HasDatabaseName("UX_sales_agency_client_request");
        builder.HasIndex(sale => new { sale.AgentUserId, sale.CreatedAtUtc });
        builder.HasOne(sale => sale.Payment).WithOne().HasForeignKey<Payment>(payment => payment.SaleId).OnDelete(DeleteBehavior.Cascade);
    }
}
