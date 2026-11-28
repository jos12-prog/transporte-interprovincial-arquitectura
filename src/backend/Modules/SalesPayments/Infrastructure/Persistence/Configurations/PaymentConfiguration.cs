using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TransportPlatform.Modules.SalesPayments.Domain.Entities;

namespace TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence.Configurations;

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments");
        builder.HasKey(payment => payment.Id);
        builder.Property(payment => payment.Id).HasColumnName("id");
        builder.Property(payment => payment.SaleId).HasColumnName("sale_id").IsRequired();
        builder.HasIndex(payment => payment.SaleId).IsUnique();
        builder.Property(payment => payment.Method).HasColumnName("method").HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(payment => payment.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(payment => payment.Amount).HasColumnName("amount").HasPrecision(12, 2).IsRequired();
        builder.Property(payment => payment.AmountReceived).HasColumnName("amount_received").HasPrecision(12, 2);
        builder.Property(payment => payment.Change).HasColumnName("change_amount").HasPrecision(12, 2).IsRequired();
        builder.Property(payment => payment.OperationCode).HasColumnName("operation_code").HasMaxLength(30);
        builder.Property(payment => payment.ApprovedAtUtc).HasColumnName("approved_at_utc").IsRequired();
    }
}
