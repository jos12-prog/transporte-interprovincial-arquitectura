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
        builder.Property(payment => payment.SaleId).HasColumnName("sale_id");
        builder.HasIndex(payment => payment.SaleId).IsUnique();
        builder.Property(payment => payment.ReservationId).HasColumnName("reservation_id");
        builder.Property(payment => payment.PassengerUserId).HasColumnName("passenger_user_id");
        builder.Property(payment => payment.ClientRequestId).HasColumnName("client_request_id");
        builder.Property(payment => payment.ProviderOrderId).HasColumnName("provider_order_id").HasMaxLength(120);
        builder.Property(payment => payment.ProviderPaymentId).HasColumnName("provider_payment_id").HasMaxLength(120);
        builder.Property(payment => payment.Method).HasColumnName("method").HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(payment => payment.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(payment => payment.Amount).HasColumnName("amount").HasPrecision(12, 2).IsRequired();
        builder.Property(payment => payment.AmountReceived).HasColumnName("amount_received").HasPrecision(12, 2);
        builder.Property(payment => payment.Change).HasColumnName("change_amount").HasPrecision(12, 2).IsRequired();
        builder.Property(payment => payment.OperationCode).HasColumnName("operation_code").HasMaxLength(30);
        builder.Property(payment => payment.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("now()").IsRequired();
        builder.Property(payment => payment.ApprovedAtUtc).HasColumnName("approved_at_utc");
        builder.Property(payment => payment.RefundedAtUtc).HasColumnName("refunded_at_utc");
        builder.Property(payment => payment.UserMessage).HasColumnName("user_message").HasMaxLength(500);
        builder.HasIndex(payment => payment.ProviderOrderId).IsUnique().HasDatabaseName("UX_payments_provider_order_id")
            .HasFilter("provider_order_id IS NOT NULL");
        builder.HasIndex(payment => payment.ProviderPaymentId).IsUnique().HasDatabaseName("UX_payments_provider_payment_id")
            .HasFilter("provider_payment_id IS NOT NULL");
        builder.HasIndex(payment => new { payment.PassengerUserId, payment.ReservationId, payment.ClientRequestId })
            .IsUnique().HasDatabaseName("UX_payments_passenger_reservation_request")
            .HasFilter("client_request_id IS NOT NULL");
        builder.HasIndex(payment => payment.ReservationId).IsUnique().HasDatabaseName("UX_payments_pending_reservation")
            .HasFilter("reservation_id IS NOT NULL AND status = 'Pending'");
    }
}
