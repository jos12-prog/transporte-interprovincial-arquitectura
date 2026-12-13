using System.Security.Cryptography;
using System.Text;
using TransportPlatform.Modules.Reservations.Application.Contracts;

namespace TransportPlatform.Modules.Reservations.Application.UseCases;

public sealed class ReleaseReservationHoldUseCase(IReservationRepository repository, TimeProvider timeProvider)
{
    public async Task ExecuteAsync(Guid reservationId, Guid passengerUserId, string? holdToken, CancellationToken cancellationToken = default)
    {
        if (reservationId == Guid.Empty || passengerUserId == Guid.Empty || string.IsNullOrWhiteSpace(holdToken))
        {
            throw new ReservationNotFoundException("La retención no existe o no te pertenece.");
        }

        var tokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(holdToken)));
        var released = await repository.CancelHoldAsync(reservationId, passengerUserId, tokenHash, timeProvider.GetUtcNow(), cancellationToken);
        if (!released)
        {
            throw new ReservationNotFoundException("La retención no existe o no te pertenece.");
        }
    }
}
