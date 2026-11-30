using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TransportPlatform.Modules.Reservations.Domain.Entities;

namespace TransportPlatform.Modules.Reservations.Infrastructure.Persistence.Configurations;

public sealed class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> builder)
    {
        builder.ToTable("tickets");
        builder.HasKey(ticket => ticket.Id);
        builder.Property(ticket => ticket.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(ticket => ticket.ReservationSeatId).HasColumnName("reservation_seat_id").IsRequired();
        builder.Property(ticket => ticket.Code).HasColumnName("ticket_code").HasMaxLength(40).IsRequired();
        builder.Property(ticket => ticket.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(ticket => ticket.IssuedAtUtc).HasColumnName("issued_at_utc").IsRequired();
        builder.HasIndex(ticket => ticket.Code).IsUnique().HasDatabaseName("UX_tickets_ticket_code");
        builder.HasIndex(ticket => ticket.ReservationSeatId).IsUnique();
    }
}
