using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TransportPlatform.Modules.AuditNotifications.Domain.Entities;
using TransportPlatform.Modules.AuditNotifications.Domain.Enums;

namespace TransportPlatform.Modules.AuditNotifications.Infrastructure.Persistence;

public sealed class NotificationDeliveryConfiguration : IEntityTypeConfiguration<NotificationDelivery>
{
    public void Configure(EntityTypeBuilder<NotificationDelivery> builder)
    {
        builder.ToTable("notification_deliveries");
        builder.HasKey(delivery => delivery.Id);
        builder.Property(delivery => delivery.Id).HasColumnName("id");
        builder.Property(delivery => delivery.MessageId).HasColumnName("message_id").IsRequired();
        builder.Property(delivery => delivery.RecipientKey).HasColumnName("recipient_key").HasMaxLength(64).IsRequired();
        builder.Property(delivery => delivery.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(delivery => delivery.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.Property(delivery => delivery.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        builder.Property(delivery => delivery.MetaMessageId).HasColumnName("meta_message_id").HasMaxLength(160);
        builder.Property(delivery => delivery.LastError).HasColumnName("last_error").HasMaxLength(500);
        builder.Property(delivery => delivery.AttemptCount).HasColumnName("attempt_count").HasDefaultValue(0).IsRequired();
        builder.HasIndex(delivery => new { delivery.MessageId, delivery.RecipientKey }).IsUnique()
            .HasDatabaseName("UX_notification_deliveries_message_recipient");
    }
}
