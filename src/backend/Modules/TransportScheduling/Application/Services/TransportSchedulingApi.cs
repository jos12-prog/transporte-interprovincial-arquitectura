using TransportPlatform.Modules.TransportScheduling.Application.Contracts;
using TransportPlatform.Modules.TransportScheduling.Application.UseCases;
using TransportPlatform.Modules.TransportScheduling.Domain.Entities;
using TransportPlatform.Shared.Contracts.Modules;
using TransportPlatform.Shared.Contracts.Trips;

namespace TransportPlatform.Modules.TransportScheduling.Application.Services;

public sealed class TransportSchedulingApi(
    ITripSearchReadRepository tripSearchRepository,
    IReservationsApi reservationsApi,
    IVehicleModelAdministrationRepository? vehicleModelRepository = null,
    ICompaniesAgenciesApi? companiesAgencies = null) : ITransportSchedulingApi, ITransportSchedulingAdminApi
{
    private IVehicleModelAdministrationRepository AdminRepository => vehicleModelRepository
        ?? throw new InvalidOperationException("Vehicle model administration is not configured.");

    public async Task<IReadOnlyList<string>> GetActiveRouteCitiesAsync(CancellationToken cancellationToken = default)
    {
        if (companiesAgencies is null)
            throw new InvalidOperationException("Company status lookup is not configured.");

        var candidates = await tripSearchRepository.GetActiveRouteCitiesAsync(cancellationToken);
        if (candidates.Count == 0) return Array.Empty<string>();

        var statuses = await companiesAgencies.GetPublicCompanyStatusesAsync(
            candidates.Select(candidate => candidate.CompanyId).Distinct().ToArray(), cancellationToken);
        var activeCompanyIds = statuses.Where(status => status.IsActive).Select(status => status.CompanyId).ToHashSet();
        return candidates.Where(candidate => activeCompanyIds.Contains(candidate.CompanyId))
            .Select(candidate => candidate.City.Trim())
            .Where(city => city.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(city => city, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public async Task<IReadOnlyList<VehicleModelAdminDto>> GetVehicleModelsAsync(bool activeOnly, CancellationToken cancellationToken = default)
    {
        var models = await AdminRepository.GetVehicleModelsAsync(activeOnly, cancellationToken);
        var vehicleCounts = await AdminRepository.GetVehicleCountsByModelAsync(cancellationToken);
        return models.Select(model => ToDto(model, vehicleCounts.GetValueOrDefault(model.Id))).ToArray();
    }

    public async Task<VehicleModelAdminDto?> GetVehicleModelAsync(Guid vehicleModelId, CancellationToken cancellationToken = default)
    {
        var model = await AdminRepository.GetVehicleModelAsync(vehicleModelId, cancellationToken);
        return model is null ? null : await ToDtoAsync(model, cancellationToken);
    }

    public async Task<VehicleModelAdminDto> CreateVehicleModelAsync(SaveVehicleModelRequest request, CancellationToken cancellationToken = default)
    {
        var model = await new SaveVehicleModelUseCase(AdminRepository).ExecuteAsync(null, request, cancellationToken);
        return await ToDtoAsync(model, cancellationToken);
    }

    public async Task<VehicleModelAdminDto?> UpdateVehicleModelAsync(Guid vehicleModelId, SaveVehicleModelRequest request, CancellationToken cancellationToken = default)
    {
        var model = await new SaveVehicleModelUseCase(AdminRepository).ExecuteAsync(vehicleModelId, request, cancellationToken);
        return await ToDtoAsync(model, cancellationToken);
    }

    public async Task<VehicleModelAdminDto?> SetVehicleModelActiveAsync(Guid vehicleModelId, bool isActive, CancellationToken cancellationToken = default)
    {
        var model = await new SetVehicleModelActiveUseCase(AdminRepository).ExecuteAsync(vehicleModelId, isActive, cancellationToken);
        return await ToDtoAsync(model, cancellationToken);
    }

    public Task DeleteVehicleModelAsync(Guid vehicleModelId, CancellationToken cancellationToken = default) =>
        new DeleteVehicleModelUseCase(AdminRepository).ExecuteAsync(vehicleModelId, cancellationToken);

    public async Task<IReadOnlyList<ScheduledTripSummary>> SearchTripsAsync(
        TripSearchCriteria criteria,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(criteria);

        var trips = await tripSearchRepository.SearchTripsAsync(criteria, cancellationToken);
        if (trips.Count == 0)
        {
            return trips;
        }

        if (companiesAgencies is not null)
        {
            var agencies = await companiesAgencies.GetPublicAgenciesAsync(trips.Select(item => item.AgencyId).Distinct().ToArray(), cancellationToken);
            var activeIds = agencies.Where(item => item.AgencyIsActive && item.CompanyIsActive).Select(item => item.AgencyId).ToHashSet();
            trips = trips.Where(item => activeIds.Contains(item.AgencyId)).ToArray();
            if (trips.Count == 0) return trips;
        }

        var counts = await reservationsApi.GetAvailableSeatCountsAsync(
            trips.Select(trip => trip.TripId).Distinct().ToArray(), cancellationToken);

        return trips.Select(trip => trip with
        {
            AvailableSeats = counts.GetValueOrDefault(trip.TripId)
        }).ToArray();
    }

    public Task<SeatLayoutDto?> GetSeatLayoutAsync(Guid tripId, CancellationToken cancellationToken = default) =>
        tripSearchRepository.GetSeatLayoutAsync(tripId, cancellationToken);

    public Task<OnlineTripPaymentDetails?> GetOnlineTripPaymentDetailsAsync(Guid tripId, CancellationToken cancellationToken = default) =>
        tripSearchRepository.GetOnlineTripPaymentDetailsAsync(tripId, cancellationToken);

    private async Task<VehicleModelAdminDto> ToDtoAsync(VehicleModel model, CancellationToken cancellationToken) =>
        ToDto(model, await AdminRepository.GetVehicleCountAsync(model.Id, cancellationToken));

    private static VehicleModelAdminDto ToDto(VehicleModel model, int vehicleCount) => new(
            model.Id,
            model.Name,
            model.Category,
            model.Capacity,
            model.SeatLayout.Seats.Select(seat => new SeatPositionContract(seat.Number, seat.Floor, seat.Row, seat.Column)).ToArray(),
            model.IsActive,
            vehicleCount > 0,
            vehicleCount);
}
