using TransportPlatform.Modules.TransportScheduling.Application.Contracts;
using TransportPlatform.Modules.TransportScheduling.Domain.Entities;

namespace TransportPlatform.Modules.TransportScheduling.Application.UseCases;

public sealed class SaveFareUseCase
{
    private static readonly TimeZoneInfo LimaZone = ResolveLimaZone();
    private readonly IAgencyCatalogRepository repository;
    private readonly IAgencyScopeValidator scopeValidator;
    private readonly TimeProvider timeProvider;
    private readonly IFareChangeCoordinator? fareChangeCoordinator;
    public int TripsRepriced { get; private set; }

    public SaveFareUseCase(IAgencyCatalogRepository repository, IAgencyScopeValidator scopeValidator, TimeProvider? timeProvider = null,
        IFareChangeCoordinator? fareChangeCoordinator = null)
    {
        this.repository = repository;
        this.scopeValidator = scopeValidator;
        this.timeProvider = timeProvider ?? TimeProvider.System;
        this.fareChangeCoordinator = fareChangeCoordinator;
    }

    public async Task<Fare> ExecuteAsync(Guid routeId, Guid? fareId, AgencyOperationScope scope, SaveFareInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        await AgencyCatalogUseCaseSupport.ValidateScopeAsync(scope, scopeValidator, cancellationToken);
        if (!await repository.RouteExistsAsync(routeId, scope.CompanyId, cancellationToken))
            throw new AgencyCatalogNotFoundException("Route was not found.");
        if (input.Price <= 0 || string.IsNullOrWhiteSpace(input.Currency))
            throw new AgencyCatalogValidationException("A positive fare price and currency are required.");
        if (input.Type == FareType.Special && string.IsNullOrWhiteSpace(input.Name))
            throw new AgencyCatalogValidationException("Special fare name is required.");
        if (input.Name is not null && (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 60))
            throw new AgencyCatalogValidationException("Fare name must contain 1 to 60 characters.");

        var todayLima = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), LimaZone).DateTime);
        var validFrom = input.Type == FareType.Base ? todayLima : input.ValidFrom;
        var validTo = input.Type == FareType.Base ? null : input.ValidTo;
        if (validTo.HasValue && validTo.Value < validFrom)
            throw new AgencyCatalogValidationException("Fare end date cannot precede start date.");
        var existingFares = await repository.GetFaresAsync(routeId, scope.CompanyId, cancellationToken);
        if (input.Type == FareType.Special && await repository.FarePeriodOverlapsAsync(
                routeId, scope.CompanyId, input.Type, validFrom, validTo, fareId, cancellationToken))
            throw new AgencyCatalogConflictException("The fare period overlaps another fare of the same type and route.");
        var changes = new List<Fare>();
        if (input.Type == FareType.Base)
        {
            var previousBase = existingFares
                .Where(fare => fare.Type == FareType.Base && fare.IsActive && fare.Id != fareId && fare.ValidFrom < todayLima &&
                    (!fare.ValidTo.HasValue || fare.ValidTo.Value >= todayLima))
                .OrderByDescending(fare => fare.ValidFrom).FirstOrDefault();
            if (previousBase is not null)
            {
                previousBase.Update(previousBase.ValidFrom, todayLima.AddDays(-1), previousBase.Price, previousBase.Currency, previousBase.Name);
                changes.Add(previousBase);
            }
        }

        Fare fare;
        if (fareId is null)
        {
            fare = new Fare(Guid.NewGuid(), scope.CompanyId, routeId, input.Type, validFrom, validTo, input.Price, input.Currency, input.Name);
        }
        else
        {
            fare = await repository.GetFareAsync(fareId.Value, routeId, scope.CompanyId, cancellationToken)
                ?? throw new AgencyCatalogNotFoundException("Fare was not found.");
            fare.Update(validFrom, validTo, input.Price, input.Currency, input.Name);
        }
        var changedIds = changes.Select(change => change.Id).Append(fare.Id).ToHashSet();
        if (existingFares.Any(existing => !changedIds.Contains(existing.Id) &&
                existing.Type == fare.Type && existing.ValidFrom <= (fare.ValidTo ?? DateOnly.MaxValue) &&
                (!existing.ValidTo.HasValue || existing.ValidTo.Value >= fare.ValidFrom)))
            throw new AgencyCatalogConflictException("The fare period overlaps another fare of the same type and route.");
        changes.Add(fare);

        if (fareChangeCoordinator is not null)
            TripsRepriced = await fareChangeCoordinator.SaveAndRepriceAsync(scope.CompanyId, routeId, changes, cancellationToken);
        else
        {
            foreach (var change in changes)
            {
                if (change.Id == fare.Id && fareId is null) await repository.AddFareAsync(change, cancellationToken);
                else await repository.SaveFareAsync(change, cancellationToken);
            }
        }
        return fare;
    }

    private static TimeZoneInfo ResolveLimaZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("America/Lima"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time"); }
    }
}

public sealed class SetFareActiveUseCase(IAgencyCatalogRepository repository, IAgencyScopeValidator scopeValidator, IFareChangeCoordinator? fareChangeCoordinator = null)
{
    public int TripsRepriced { get; private set; }
    public async Task<Fare> ExecuteAsync(Guid routeId, Guid fareId, AgencyOperationScope scope, bool isActive, CancellationToken cancellationToken = default)
    {
        await AgencyCatalogUseCaseSupport.ValidateScopeAsync(scope, scopeValidator, cancellationToken);
        var fare = await repository.GetFareAsync(fareId, routeId, scope.CompanyId, cancellationToken)
            ?? throw new AgencyCatalogNotFoundException("Fare was not found.");
        fare.SetActive(isActive);
        if (fareChangeCoordinator is not null)
            TripsRepriced = await fareChangeCoordinator.SaveAndRepriceAsync(scope.CompanyId, routeId, [fare], cancellationToken);
        else
            await repository.SaveFareAsync(fare, cancellationToken);
        return fare;
    }
}
