using TransportPlatform.Modules.Reservations.Application.Contracts;
using TransportPlatform.Modules.Reservations.Domain.Entities;
using TransportPlatform.Modules.Reservations.Domain.Enums;

namespace TransportPlatform.Modules.Reservations.Application.UseCases;

public sealed class UpdateReservationCheckoutUseCase(IReservationRepository repository, TimeProvider timeProvider)
{
    public async Task ExecuteAsync(Guid reservationId, Guid passengerUserId,
        UpdateReservationCheckoutRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (reservationId == Guid.Empty || passengerUserId == Guid.Empty)
            throw new ReservationValidationException("A reservation and authenticated passenger are required.");
        if (request.Passengers is null || request.Passengers.Count is < 1 or > Reservation.MaximumSeatsPerHold)
            throw new ReservationValidationException("Passenger data is required for each held seat.");
        if (request.Passengers.Any(item => item.ReservationSeatId == Guid.Empty) ||
            request.Passengers.Select(item => item.ReservationSeatId).Distinct().Count() != request.Passengers.Count)
            throw new ReservationValidationException("Passenger seat identifiers must be unique and non-empty.");

        var reservation = await repository.GetOwnedReservationForCheckoutAsync(reservationId, passengerUserId, cancellationToken)
            ?? throw new ReservationNotFoundException("Reservation was not found.");
        var now = timeProvider.GetUtcNow();
        if (reservation.Status != ReservationStatus.Held || reservation.ExpiresAtUtc <= now)
            throw new ReservationConflictException("The hold is no longer active.");

        var byId = reservation.Seats.ToDictionary(seat => seat.Id);
        if (request.Passengers.Count != byId.Count || request.Passengers.Any(item => !byId.ContainsKey(item.ReservationSeatId)))
            throw new ReservationValidationException("Passenger data must match every seat in the hold.");

        try
        {
            reservation.UpdateContactDetails(request.ContactPhone, request.ContactEmail, request.WhatsappConsent, now);
            foreach (var input in request.Passengers)
            {
                var passenger = new PassengerDetails(input.DocumentType, input.DocumentNumber,
                    input.FirstNames, input.LastNames, request.ContactPhone);
                byId[input.ReservationSeatId].UpdatePassengerDuringHold(passenger);
            }
        }
        catch (ArgumentException exception)
        {
            throw new ReservationValidationException(exception.Message);
        }

        await repository.SaveCheckoutChangesAsync(cancellationToken);
    }
}
