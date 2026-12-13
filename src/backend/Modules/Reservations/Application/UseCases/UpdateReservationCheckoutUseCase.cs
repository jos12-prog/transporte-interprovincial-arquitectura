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
            throw new ReservationValidationException("Se requiere una reserva y un pasajero autenticado.");
        if (request.Passengers is null || request.Passengers.Count is < 1 or > Reservation.MaximumSeatsPerHold)
            throw new ReservationValidationException("Ingresa los datos de cada pasajero (entre 1 y 10 asientos).");
        if (request.Passengers.Any(item => item.ReservationSeatId == Guid.Empty) ||
            request.Passengers.Select(item => item.ReservationSeatId).Distinct().Count() != request.Passengers.Count)
            throw new ReservationValidationException("Los asientos de los pasajeros no son válidos. Vuelve a seleccionarlos.");

        var reservation = await repository.GetOwnedReservationForCheckoutAsync(reservationId, passengerUserId, cancellationToken)
            ?? throw new ReservationNotFoundException("La reserva no existe o no te pertenece.");
        var now = timeProvider.GetUtcNow();
        if (reservation.Status != ReservationStatus.Held || reservation.ExpiresAtUtc <= now)
            throw new ReservationConflictException("La retención ya no está activa. Vuelve a elegir tus asientos.");

        var byId = reservation.Seats.ToDictionary(seat => seat.Id);
        if (request.Passengers.Count != byId.Count || request.Passengers.Any(item => !byId.ContainsKey(item.ReservationSeatId)))
            throw new ReservationValidationException("Los datos de los pasajeros no coinciden con los asientos retenidos.");

        try
        {
            reservation.UpdateContactDetails(request.ContactPhone, request.ContactEmail, request.WhatsappConsent, now);
        }
        catch (ArgumentException exception)
        {
            throw new ReservationValidationException(MapPassengerError(exception, null));
        }

        var position = 0;
        foreach (var input in request.Passengers)
        {
            position++;
            try
            {
                var passenger = new PassengerDetails(input.DocumentType, input.DocumentNumber,
                    input.FirstNames, input.LastNames, request.ContactPhone);
                byId[input.ReservationSeatId].UpdatePassengerDuringHold(passenger);
            }
            catch (ArgumentException exception)
            {
                var prefix = request.Passengers.Count > 1 ? $"Pasajero {position}: " : string.Empty;
                throw new ReservationValidationException(prefix + MapPassengerError(exception, input.DocumentType));
            }
        }

        await repository.SaveCheckoutChangesAsync(cancellationToken);
    }

    // Traduce la excepción de dominio (en inglés) a un mensaje claro en español, sin texto técnico ni datos personales.
    private static string MapPassengerError(ArgumentException exception, PassengerDocumentType? documentType) =>
        exception.ParamName switch
        {
            "documentNumber" when documentType == PassengerDocumentType.Dni => "El DNI debe tener 8 dígitos.",
            "documentNumber" => "El número de documento no es válido: usa hasta 32 caracteres sin espacios.",
            "documentType" => "Selecciona un tipo de documento válido.",
            "firstNames" => "Ingresa los nombres del pasajero.",
            "lastNames" => "Ingresa los apellidos del pasajero.",
            "phone" => "El celular debe tener 9 dígitos y empezar con 9.",
            "email" => "Ingresa un correo válido.",
            _ => "Revisa los datos de los pasajeros."
        };
}
