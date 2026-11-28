using TransportPlatform.Shared.Contracts.Reservations;

namespace TransportPlatform.Shared.Contracts.Modules;

public interface IReservationsCounterSalesApi
{
    Task<ConfirmedCounterReservation> ConfirmCounterReservationAsync(
        ConfirmCounterReservationRequest request,
        CancellationToken cancellationToken = default);

    Task<CounterReservationSummary?> GetCounterReservationSummaryAsync(Guid reservationId, CancellationToken cancellationToken = default);
}
