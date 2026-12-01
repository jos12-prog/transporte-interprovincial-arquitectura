using Microsoft.EntityFrameworkCore;
using TransportPlatform.Modules.Reservations.Domain.Enums;
using TransportPlatform.Modules.Reservations.Infrastructure.Persistence;
using TransportPlatform.Modules.SalesPayments.Domain.Enums;
using TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence;
using TransportPlatform.Modules.TransportScheduling.Domain.Entities;
using TransportPlatform.Modules.TransportScheduling.Infrastructure.Persistence;
using TransportPlatform.Shared.Contracts.Administration;

namespace TransportPlatform.Host;

/// <summary>Host adapter joining read-only module contracts without exposing module tables to MI06.</summary>
public sealed class EfAgencyDashboardContracts(
    TransportSchedulingDbContext scheduling,
    ReservationsDbContext reservations,
    SalesPaymentsDbContext sales) : IAgencyDashboardTripsApi, IAgencyDashboardReservationsApi, IAgencyDashboardSalesApi
{
    public async Task<IReadOnlyList<AgencyDashboardTrip>> GetUpcomingTripsAsync(Guid companyId, Guid agencyId,
        DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken cancellationToken = default) =>
        await scheduling.Trips.AsNoTracking().Where(trip => trip.CompanyId == companyId && trip.AgencyId == agencyId &&
            trip.Status == TripStatus.Scheduled && trip.DepartureAtUtc >= fromUtc && trip.DepartureAtUtc < toUtc)
            .OrderBy(trip => trip.DepartureAtUtc)
            .Select(trip => new AgencyDashboardTrip(trip.CompanyId, trip.AgencyId, trip.Id, trip.OriginCitySnapshot,
                trip.DestinationCitySnapshot, trip.VehicleDisplayNameSnapshot, trip.VehicleModelNameSnapshot, trip.DepartureAtUtc))
            .ToArrayAsync(cancellationToken);

    public async Task<IReadOnlyList<AgencyDashboardOccupancy>> GetConfirmedOccupancyAsync(Guid companyId, Guid agencyId,
        IReadOnlyCollection<Guid> tripIds, CancellationToken cancellationToken = default)
    {
        if (tripIds.Count == 0) return [];
        return await reservations.TripSeats.AsNoTracking().Where(seat => seat.CompanyId == companyId && seat.AgencyId == agencyId && tripIds.Contains(seat.TripId))
            .GroupBy(seat => seat.TripId)
            .Select(group => new AgencyDashboardOccupancy(group.Key, group.Count(), group.Count(seat => seat.Status == TripSeatStatus.Confirmed)))
            .ToArrayAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AgencyDashboardSalesDay>> GetSalesByDayAsync(Guid companyId, Guid agencyId,
        DateOnly fromDateLima, DateOnly toDateLima, CancellationToken cancellationToken = default)
    {
        var from = new DateTimeOffset(fromDateLima.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(-5)).ToUniversalTime();
        var to = new DateTimeOffset(toDateLima.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(-5)).ToUniversalTime();
        var rows = await sales.Sales.AsNoTracking().Include(item => item.Payment)
            .Where(item => item.CompanyId == companyId && item.AgencyId == agencyId && item.Status == SaleStatus.Issued &&
                item.CreatedAtUtc >= from && item.CreatedAtUtc < to)
            .Select(item => new { item.CreatedAtUtc, item.TotalAmount, item.SeatCount, item.Channel, item.Payment.Method })
            .ToArrayAsync(cancellationToken);
        return rows.GroupBy(item => DateOnly.FromDateTime(item.CreatedAtUtc.ToOffset(TimeSpan.FromHours(-5)).DateTime))
            .OrderBy(group => group.Key)
            .Select(group => new AgencyDashboardSalesDay(group.Key, group.Sum(item => item.TotalAmount), group.Sum(item => item.SeatCount),
                group.GroupBy(item => item.Method).Select(method => new AgencyDashboardChannelAmount(method.Key.ToString(), method.Sum(item => item.TotalAmount))).ToArray()))
            .ToArray();
    }
}
