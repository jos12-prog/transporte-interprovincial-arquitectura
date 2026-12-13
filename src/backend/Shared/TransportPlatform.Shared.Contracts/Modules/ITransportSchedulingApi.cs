using TransportPlatform.Shared.Contracts.Trips;

namespace TransportPlatform.Shared.Contracts.Modules;

public interface ITransportSchedulingApi
{
    Task<IReadOnlyList<string>> GetActiveRouteCitiesAsync(CancellationToken cancellationToken = default);

    Task<OnlineTripPaymentDetails?> GetOnlineTripPaymentDetailsAsync(Guid tripId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ScheduledTripSummary>> SearchTripsAsync(
        TripSearchCriteria criteria,
        CancellationToken cancellationToken = default);

    Task<SeatLayoutDto?> GetSeatLayoutAsync(Guid tripId, CancellationToken cancellationToken = default);
}
