using TransportPlatform.Modules.TransportScheduling.Domain.Entities;

namespace TransportPlatform.Modules.TransportScheduling.Application.UseCases;

public sealed record TripFareRepricingCandidate(Trip Trip, bool HasHeldOrConfirmedSeats);
public sealed record TripFarePriceUpdate(Guid TripId, decimal Price, string Currency);

public static class TripFareRepricingPolicy
{
    private static readonly TimeZoneInfo LimaZone = ResolveLimaZone();

    public static IReadOnlyList<TripFarePriceUpdate> SelectUpdates(IEnumerable<TripFareRepricingCandidate> candidates,
        IEnumerable<Fare> fares, DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(fares);
        var fareSnapshot = fares.ToArray();
        return candidates
            .Where(candidate => candidate.Trip.Status == TripStatus.Scheduled &&
                candidate.Trip.DepartureAtUtc > nowUtc.ToUniversalTime() && !candidate.HasHeldOrConfirmedSeats)
            .Select(candidate =>
            {
                var serviceDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(candidate.Trip.DepartureAtUtc, LimaZone).DateTime);
                var fare = Fare.ResolveFor(serviceDate, fareSnapshot);
                return fare is null || (fare.Price == candidate.Trip.Price && fare.Currency == candidate.Trip.Currency)
                    ? null
                    : new TripFarePriceUpdate(candidate.Trip.Id, fare.Price, fare.Currency);
            })
            .Where(update => update is not null)
            .Select(update => update!)
            .ToArray();
    }

    private static TimeZoneInfo ResolveLimaZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("America/Lima"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time"); }
    }
}
