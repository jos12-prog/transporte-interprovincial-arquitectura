using System.Security.Cryptography;
using System.Text;
using TransportPlatform.Modules.Reservations.Application.Contracts;
using TransportPlatform.Modules.Reservations.Domain.Entities;

namespace TransportPlatform.Modules.Reservations.Application.UseCases;

public sealed class CreateReservationHoldUseCase(IReservationRepository repository, TimeProvider timeProvider)
{
    public async Task<ReservationHoldResult> ExecuteAsync(
        CreateReservationHoldRequest request,
        Guid passengerUserId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (passengerUserId == Guid.Empty)
        {
            throw new ReservationValidationException("Inicia sesión como pasajero para retener asientos.");
        }

        if (request.TripId == Guid.Empty)
        {
            throw new ReservationValidationException("Selecciona un viaje para continuar.");
        }

        if (request.TripSeatIds is null || request.TripSeatIds.Count is < 1 or > Reservation.MaximumSeatsPerHold)
        {
            throw new ReservationValidationException($"Selecciona entre 1 y {Reservation.MaximumSeatsPerHold} asientos.");
        }

        if (request.TripSeatIds.Any(id => id == Guid.Empty) || request.TripSeatIds.Distinct().Count() != request.TripSeatIds.Count)
        {
            throw new ReservationValidationException("Los asientos seleccionados no son válidos. Vuelve a elegirlos.");
        }

        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var tokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        var now = timeProvider.GetUtcNow();
        var tripSeats = await repository.GetTripSeatsAsync(request.TripId, cancellationToken)
            ?? throw new ReservationNotFoundException("El viaje ya no está disponible para la venta.");
        var requestedIds = request.TripSeatIds.ToHashSet();
        var selectedSeats = tripSeats.Where(seat => requestedIds.Contains(seat.Id)).ToArray();
        if (selectedSeats.Length != request.TripSeatIds.Count)
        {
            throw new ReservationNotFoundException("Alguno de los asientos ya no existe en este viaje. Vuelve a elegir tus asientos.");
        }

        var companyId = selectedSeats[0].CompanyId;
        var agencyId = selectedSeats[0].AgencyId;
        if (selectedSeats.Any(seat => seat.CompanyId != companyId || seat.AgencyId != agencyId))
        {
            throw new ReservationNotFoundException("Alguno de los asientos ya no existe en este viaje. Vuelve a elegir tus asientos.");
        }

        var reservation = Reservation.CreateDigitalHold(Guid.NewGuid(), companyId, agencyId,
            request.TripId, passengerUserId, tokenHash, request.TripSeatIds, now);

        await repository.CreateHoldAsync(reservation, cancellationToken);
        return new ReservationHoldResult(reservation.Id, token,
            reservation.ExpiresAtUtc ?? throw new InvalidOperationException("A digital hold must have an expiration."));
    }
}
