using TransportPlatform.Modules.Reservations.Domain.Entities;
using TransportPlatform.Shared.Contracts.Reservations;
using TransportPlatform.Shared.Contracts.Trips;

namespace TransportPlatform.Modules.Reservations.Application.Services;

/// <summary>Builds a minimized notification snapshot from MI04-owned reservation and trip data.</summary>
public static class OnlineSaleNotificationSnapshotFactory
{
    public static OnlineSaleNotificationSnapshot Create(Reservation reservation,
        OnlineTripPaymentDetails trip, IEnumerable<(int SeatNumber, string? FirstNames)> seats)
    {
        ArgumentNullException.ThrowIfNull(reservation);
        ArgumentNullException.ThrowIfNull(trip);
        ArgumentNullException.ThrowIfNull(seats);

        var consented = reservation.WhatsappConsentAtUtc is not null;
        var hasContact = consented && !string.IsNullOrWhiteSpace(reservation.ContactPhone);
        var firstName = hasContact
            ? seats.Select(item => item.FirstNames)
                .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim().Split(' ', 2)[0]
            : null;

        return new OnlineSaleNotificationSnapshot(consented, reservation.WhatsappConsentAtUtc,
            hasContact ? firstName : null, hasContact ? reservation.ContactPhone : null,
            trip.Origin, trip.Destination, trip.DepartureAtUtc,
            seats.Select(item => item.SeatNumber).Order().ToArray());
    }
}
