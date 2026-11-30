using TransportPlatform.Modules.Reservations.Domain.Entities;

namespace TransportPlatform.Modules.Reservations.Application.Contracts;

public interface IReservationRepository
{
    Task<IReadOnlyList<TripSeat>?> GetTripSeatsAsync(Guid tripId, CancellationToken cancellationToken = default);
    Task CreateHoldAsync(Reservation reservation, CancellationToken cancellationToken = default);
    Task<Reservation?> GetOwnedReservationForCheckoutAsync(Guid reservationId, Guid passengerUserId, CancellationToken cancellationToken = default);
    Task SaveCheckoutChangesAsync(CancellationToken cancellationToken = default);
    Task<bool> CancelHoldAsync(Guid reservationId, Guid passengerUserId, string holdTokenHash, DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Guid>> GetExpiredHoldReservationIdsAsync(DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
    Task<int> ExpireHoldsAsync(DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
    Task<int> ExpireHoldsAsync(DateTimeOffset nowUtc, IReadOnlyCollection<Guid> reservationsWithPendingPayment,
        CancellationToken cancellationToken = default);
}
