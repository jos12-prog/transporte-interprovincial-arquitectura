using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TransportPlatform.Modules.Reservations.Domain.Enums;
using TransportPlatform.Modules.Reservations.Infrastructure.Persistence;
using TransportPlatform.Modules.TransportScheduling.Application.Contracts;
using TransportPlatform.Modules.TransportScheduling.Application.UseCases;
using TransportPlatform.Modules.TransportScheduling.Domain.Entities;
using TransportPlatform.Modules.TransportScheduling.Infrastructure.Persistence;
using TransportPlatform.Shared.Contracts.Modules;

namespace TransportPlatform.Host;

/// <summary>Commits fare changes and eligible trip price snapshots in the shared MI03/MI04 transaction.</summary>
public sealed class EfTripFareRepricingCoordinator(
    TransportSchedulingDbContext scheduling,
    ReservationsDbContext reservations,
    IQueriesReportsCacheControl cacheControl,
    TimeProvider timeProvider) : ITripFareRepricingCoordinator, IFareChangeCoordinator
{
    public async Task<int> SaveAndRepriceAsync(Guid companyId, Guid routeId, IReadOnlyCollection<Fare> fareChanges,
        CancellationToken cancellationToken = default) =>
        await ExecuteAsync(companyId, routeId, fareChanges, cancellationToken);

    public async Task<int> RepriceFutureTripsAsync(Guid companyId, Guid routeId, CancellationToken cancellationToken = default) =>
        await ExecuteAsync(companyId, routeId, [], cancellationToken);

    private async Task<int> ExecuteAsync(Guid companyId, Guid routeId, IReadOnlyCollection<Fare> fareChanges,
        CancellationToken cancellationToken)
    {
        reservations.Database.SetDbConnection(scheduling.Database.GetDbConnection());
        await using var transaction = await scheduling.Database.BeginTransactionAsync(cancellationToken);
        await reservations.Database.UseTransactionAsync(transaction.GetDbTransaction(), cancellationToken);
        var repricedCount = 0;
        try
        {
            await scheduling.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({routeId}::text, 0))", cancellationToken);
            foreach (var desired in fareChanges)
            {
                if (desired.CompanyId != companyId || desired.RouteId != routeId)
                    throw new InvalidOperationException("A fare change must stay within its route and company scope.");
                var persisted = await scheduling.Fares.SingleOrDefaultAsync(fare => fare.Id == desired.Id, cancellationToken);
                if (persisted is null)
                {
                    scheduling.Fares.Add(desired);
                }
                else
                {
                    if (persisted.Type != desired.Type)
                        throw new InvalidOperationException("A fare type cannot be changed.");
                    persisted.Update(desired.ValidFrom, desired.ValidTo, desired.Price, desired.Currency, desired.Name);
                    persisted.SetActive(desired.IsActive);
                }
            }

            var activeFares = await scheduling.Fares.AsNoTracking()
                .Where(fare => fare.CompanyId == companyId && fare.RouteId == routeId && fare.IsActive)
                .ToArrayAsync(cancellationToken);
            for (var index = 0; index < activeFares.Length; index++)
            for (var other = index + 1; other < activeFares.Length; other++)
                if (activeFares[index].Overlaps(activeFares[other]))
                    throw new AgencyCatalogConflictException("The fare period overlaps another fare of the same type and route.");

            await scheduling.SaveChangesAsync(cancellationToken);
            var nowUtc = timeProvider.GetUtcNow();
            var trips = await scheduling.Trips.Where(trip => trip.CompanyId == companyId && trip.RouteId == routeId &&
                trip.Status == TripStatus.Scheduled && trip.DepartureAtUtc > nowUtc)
                .OrderBy(trip => trip.DepartureAtUtc).ToListAsync(cancellationToken);
            if (trips.Count > 0)
            {
                var tripIds = trips.Select(trip => trip.Id).ToArray();
                var lockedSeats = await reservations.TripSeats
                    .FromSqlInterpolated($"SELECT * FROM reservations.trip_seats WHERE trip_id = ANY ({tripIds}) ORDER BY id FOR UPDATE")
                    .ToArrayAsync(cancellationToken);
                var protectedTrips = lockedSeats.Where(seat => seat.Status is TripSeatStatus.Held or TripSeatStatus.Confirmed)
                    .Select(seat => seat.TripId).ToHashSet();
                var updates = TripFareRepricingPolicy.SelectUpdates(trips.Select(trip => new TripFareRepricingCandidate(trip,
                        protectedTrips.Contains(trip.Id))), activeFares, nowUtc)
                    .ToDictionary(update => update.TripId);
                foreach (var trip in trips)
                    if (updates.TryGetValue(trip.Id, out var update)) trip.UpdateFareSnapshot(update.Price, update.Currency);
                repricedCount = updates.Count;
                await scheduling.SaveChangesAsync(cancellationToken);
                await reservations.SaveChangesAsync(cancellationToken);
            }
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
        finally
        {
            await reservations.Database.UseTransactionAsync(null, cancellationToken);
        }
        await cacheControl.InvalidateTripSearchAsync(cancellationToken);
        return repricedCount;
    }
}
