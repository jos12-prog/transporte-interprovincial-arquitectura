using TransportPlatform.Modules.TransportScheduling.Application.Contracts;
using TransportPlatform.Modules.TransportScheduling.Domain.Entities;
using TransportPlatform.Shared.Contracts.Modules;

namespace TransportPlatform.Modules.TransportScheduling.Application.UseCases;

public sealed class ScheduleTripsBatchUseCase
{
    private static readonly TimeZoneInfo LimaZone = ResolveLimaZone();
    private readonly IAgencyCatalogRepository repository;
    private readonly IAgencyScopeValidator scopeValidator;
    private readonly IVehicleModelAdministrationRepository vehicleModels;
    private readonly ScheduleTripUseCase scheduleTrip;
    private readonly IQueriesReportsCacheControl cacheControl;
    private readonly RecurringTripCandidateGenerator generator;
    private readonly TimeProvider timeProvider;

    public ScheduleTripsBatchUseCase(IAgencyCatalogRepository repository, IAgencyScopeValidator scopeValidator,
        IVehicleModelAdministrationRepository vehicleModels, ITripSchedulingCoordinator coordinator,
        IQueriesReportsCacheControl cacheControl, TimeProvider? timeProvider = null)
    {
        this.repository = repository;
        this.scopeValidator = scopeValidator;
        this.vehicleModels = vehicleModels;
        this.cacheControl = cacheControl;
        this.scheduleTrip = new ScheduleTripUseCase(repository, scopeValidator, vehicleModels, coordinator);
        this.timeProvider = timeProvider ?? TimeProvider.System;
        generator = new RecurringTripCandidateGenerator();
    }

    public async Task<ScheduleTripBatchResult> ExecuteAsync(AgencyOperationScope scope, ScheduleTripBatchInput input,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        await AgencyCatalogUseCaseSupport.ValidateScopeAsync(scope, scopeValidator, cancellationToken);
        if (input.RouteId == Guid.Empty || input.VehicleId == Guid.Empty)
            throw new AgencyCatalogValidationException("A route and vehicle are required.");
        IReadOnlyList<RecurringTripCandidate> generated;
        try
        {
            generated = generator.Generate(input.FromDate, input.ToDate, input.Weekdays, input.DepartureTimes, input.DurationMinutes);
        }
        catch (ArgumentException exception)
        {
            throw new AgencyCatalogValidationException(exception.Message);
        }

        var route = await repository.GetRouteAsync(input.RouteId, scope.CompanyId, cancellationToken);
        var vehicle = await repository.GetVehicleAsync(input.VehicleId, scope.CompanyId, scope.AgencyId, cancellationToken);
        var model = vehicle is null ? null : await vehicleModels.GetVehicleModelAsync(vehicle.VehicleModelId, cancellationToken);
        IReadOnlyList<Fare> fares = route is null ? Array.Empty<Fare>() : await repository.GetFaresAsync(route.Id, scope.CompanyId, cancellationToken);
        var nowUtc = timeProvider.GetUtcNow();
        var candidates = new List<TripBatchItem>();
        var created = new List<TripBatchItem>();
        var skipped = new List<TripBatchItem>();
        var acceptedIntervals = new List<(DateTimeOffset From, DateTimeOffset To)>();

        foreach (var candidate in generated)
        {
            var item = new TripBatchItem(candidate.ServiceDate, candidate.LocalDepartureTime,
                candidate.DepartureAtUtc, candidate.ArrivalAtUtc);
            var reason = await GetOmissionReason(candidate, route, vehicle, model, fares, nowUtc, cancellationToken);
            if (reason is null && acceptedIntervals.Any(interval => interval.From < candidate.ArrivalAtUtc && candidate.DepartureAtUtc < interval.To))
                reason = "El vehículo ya tiene un candidato de viaje en ese horario.";
            if (reason is null && !input.DryRun)
            {
                try
                {
                    var trip = await scheduleTrip.ExecuteAsync(scope,
                        new ScheduleTripInput(input.RouteId, input.VehicleId, candidate.DepartureAtUtc, candidate.ArrivalAtUtc), cancellationToken);
                    item = item with { TripId = trip.Id };
                    created.Add(item);
                    acceptedIntervals.Add((candidate.DepartureAtUtc, candidate.ArrivalAtUtc));
                }
                catch (AgencyCatalogConflictException exception)
                {
                    reason = exception.Message;
                }
            }
            else if (reason is null)
            {
                acceptedIntervals.Add((candidate.DepartureAtUtc, candidate.ArrivalAtUtc));
            }

            if (reason is not null)
            {
                item = item with { OmittedReason = reason };
                skipped.Add(item);
            }
            candidates.Add(item);
        }

        if (!input.DryRun && created.Count > 0)
            await cacheControl.InvalidateTripSearchAsync(cancellationToken);

        return new ScheduleTripBatchResult(input.DryRun, candidates, created, skipped);
    }

    private async Task<string?> GetOmissionReason(RecurringTripCandidate candidate, Route? route, Vehicle? vehicle,
        VehicleModel? model, IReadOnlyList<Fare> fares, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        if (candidate.DepartureAtUtc <= nowUtc) return "La salida ya pasó.";
        if (route is null) return "La ruta no existe.";
        if (!route.IsActive) return "La ruta está inactiva.";
        if (vehicle is null) return "El vehículo no existe en la agencia activa.";
        if (!vehicle.IsActive) return "El vehículo está inactivo.";
        if (model is null) return "El modelo del vehículo no existe.";
        if (!model.IsActive) return "El modelo del vehículo está inactivo.";
        var localDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(candidate.DepartureAtUtc, LimaZone).DateTime);
        if (Fare.ResolveFor(localDate, fares) is null) return "La ruta no tiene tarifa vigente para esa fecha.";
        if (await repository.HasOverlappingScheduledTripAsync(vehicle.Id, candidate.DepartureAtUtc,
                candidate.ArrivalAtUtc, cancellationToken: cancellationToken)) return "El vehículo ya tiene un viaje en ese horario.";
        return null;
    }

    private static TimeZoneInfo ResolveLimaZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("America/Lima"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time"); }
    }
}
