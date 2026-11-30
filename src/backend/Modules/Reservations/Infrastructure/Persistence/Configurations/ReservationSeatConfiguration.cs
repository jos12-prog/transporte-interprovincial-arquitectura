using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TransportPlatform.Modules.Reservations.Domain.Entities;

namespace TransportPlatform.Modules.Reservations.Infrastructure.Persistence.Configurations;

public sealed class ReservationSeatConfiguration : IEntityTypeConfiguration<ReservationSeat>
{
    public void Configure(EntityTypeBuilder<ReservationSeat> builder)
    {
        builder.ToTable("reservation_seats");
        builder.HasKey(seat => seat.Id);
        builder.Property(seat => seat.Id).HasColumnName("id");
        builder.Property(seat => seat.ReservationId).HasColumnName("reservation_id").IsRequired();
        builder.Property(seat => seat.TripSeatId).HasColumnName("trip_seat_id").IsRequired();
        builder.Property(seat => seat.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.OwnsOne(seat => seat.Passenger, passenger =>
        {
            passenger.Property(value => value.Dni).HasColumnName("dni").HasMaxLength(8).IsRequired(false);
            passenger.Property(value => value.DocumentType).HasColumnName("document_type").HasConversion<string>().HasMaxLength(16).IsRequired(false);
            passenger.Property(value => value.DocumentNumber).HasColumnName("document_number").HasMaxLength(32).IsRequired(false);
            passenger.Property(value => value.FirstNames).HasColumnName("first_name").HasMaxLength(160);
            passenger.Property(value => value.LastNames).HasColumnName("last_name").HasMaxLength(160);
            passenger.Property(value => value.Phone).HasColumnName("phone").HasMaxLength(9).IsRequired(false);
        });
        builder.Navigation(seat => seat.Passenger).IsRequired(false);
        builder.HasOne(seat => seat.Ticket).WithOne().HasForeignKey<Ticket>(ticket => ticket.ReservationSeatId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(seat => seat.TripSeatId)
            .IsUnique()
            .HasDatabaseName("UX_reservation_seats_active_trip_seat")
            .HasFilter("status IN ('Held', 'Confirmed')");
        builder.HasIndex(seat => new { seat.ReservationId, seat.Status });
    }
}
