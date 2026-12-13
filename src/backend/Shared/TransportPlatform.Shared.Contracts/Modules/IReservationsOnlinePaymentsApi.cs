using TransportPlatform.Shared.Contracts.Reservations;

namespace TransportPlatform.Shared.Contracts.Modules;

/// <summary>Public MI04 contract used by MI05 to inspect and transition a passenger-owned reservation.</summary>
public interface IReservationsOnlinePaymentsApi
{
    Task<OnlineReservationPaymentSummary?> GetOwnedPaymentReservationAsync(
        Guid reservationId,
        Guid passengerUserId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<OnlinePassengerReservationSummary>> GetPassengerReservationsAsync(
        Guid passengerUserId,
        CancellationToken cancellationToken = default);

    Task<OnlinePassengerTicketPdfDetails?> GetOwnedPassengerTicketPdfDetailsAsync(
        Guid passengerUserId,
        string ticketCode,
        CancellationToken cancellationToken = default);

    /// <summary>Pasajes emitidos de una reserva digital propia; ajena, inexistente o sin pasajes emitidos devuelve null.</summary>
    Task<OnlineReservationTicketsDetails?> GetOwnedReservationTicketsAsync(
        Guid passengerUserId,
        Guid reservationId,
        CancellationToken cancellationToken = default);

    Task<ConfirmedOnlineReservation> ConfirmOwnedReservationAsync(
        ConfirmOnlineReservationRequest request,
        CancellationToken cancellationToken = default);

    Task<bool> ReleaseOwnedReservationAsync(
        ReleaseOnlineReservationRequest request,
        CancellationToken cancellationToken = default);
}
