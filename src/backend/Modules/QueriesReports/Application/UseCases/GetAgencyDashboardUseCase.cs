using TransportPlatform.Shared.Contracts.Administration;

namespace TransportPlatform.Modules.QueriesReports.Application.UseCases;

public sealed class GetAgencyDashboardUseCase
{
    private static readonly TimeZoneInfo LimaZone = ResolveLimaZone();
    private readonly IAgencyDashboardTripsApi tripsApi;
    private readonly IAgencyDashboardReservationsApi reservationsApi;
    private readonly IAgencyDashboardSalesApi salesApi;
    private readonly TimeProvider timeProvider;

    public GetAgencyDashboardUseCase(IAgencyDashboardTripsApi tripsApi, IAgencyDashboardReservationsApi reservationsApi,
        IAgencyDashboardSalesApi salesApi, TimeProvider? timeProvider = null)
    {
        this.tripsApi = tripsApi;
        this.reservationsApi = reservationsApi;
        this.salesApi = salesApi;
        this.timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<AgencyDashboardResult> ExecuteAsync(Guid companyId, Guid agencyId, CancellationToken cancellationToken = default)
    {
        if (companyId == Guid.Empty || agencyId == Guid.Empty) throw new ArgumentException("A valid company and agency are required.");
        var nowUtc = timeProvider.GetUtcNow();
        var nowLima = TimeZoneInfo.ConvertTime(nowUtc, LimaZone);
        var today = DateOnly.FromDateTime(nowLima.DateTime);
        var startTodayUtc = ToUtc(today.ToDateTime(TimeOnly.MinValue));
        var startMonth = new DateOnly(today.Year, today.Month, 1);
        var startUpcomingUtc = nowUtc.ToUniversalTime();
        var endUpcomingUtc = ToUtc(today.AddDays(7).ToDateTime(TimeOnly.MinValue));

        var tripRows = await tripsApi.GetUpcomingTripsAsync(companyId, agencyId, startUpcomingUtc, endUpcomingUtc, cancellationToken);
        var scopedTrips = tripRows.Where(trip => trip.CompanyId == companyId && trip.AgencyId == agencyId &&
            trip.DepartureAtUtc >= startUpcomingUtc && trip.DepartureAtUtc < endUpcomingUtc)
            .OrderBy(trip => trip.DepartureAtUtc).ToArray();
        var occupancyRows = await reservationsApi.GetConfirmedOccupancyAsync(companyId, agencyId,
            scopedTrips.Select(trip => trip.TripId).ToArray(), cancellationToken);
        var occupancy = occupancyRows.GroupBy(row => row.TripId).ToDictionary(group => group.Key, group => group.First());
        var trips = scopedTrips.Select(trip =>
        {
            occupancy.TryGetValue(trip.TripId, out var count);
            var capacity = Math.Max(0, count?.Capacity ?? 0);
            var sold = Math.Clamp(count?.ConfirmedSeats ?? 0, 0, capacity);
            var percent = capacity == 0 ? 0m : decimal.Round((decimal)sold / capacity * 100m, 2);
            return new AgencyDashboardTripItem(trip.TripId, trip.Origin, trip.Destination, trip.VehicleName,
                trip.VehicleModelName, trip.DepartureAtUtc, capacity, sold, percent);
        }).ToArray();
        var daily = await salesApi.GetSalesByDayAsync(companyId, agencyId, startMonth, today, cancellationToken);
        var scopedDaily = daily.Where(item => item.LocalDate >= startMonth && item.LocalDate <= today).ToArray();
        var todaySales = scopedDaily.SingleOrDefault(item => item.LocalDate == today);
        var upcoming = trips.Take(8).ToArray();
        var alerts = trips.Where(trip => trip.DepartureAtUtc <= nowUtc.AddHours(48) && trip.OccupancyPercent >= 70m)
            .Select(trip => new AgencyDashboardAlert(trip.TripId, trip.Destination, trip.DepartureAtUtc,
                trip.ConfirmedSeats, trip.Capacity, trip.OccupancyPercent)).ToArray();
        var average = trips.Length == 0 ? 0m : decimal.Round(trips.Average(trip => trip.OccupancyPercent), 2);
        var salesByChannel = todaySales?.Channels ?? [];
        var monthSales = scopedDaily.Sum(item => item.TotalAmount);
        var lastFourteenDays = today.AddDays(-13);
        var chartRows = scopedDaily.Where(item => item.LocalDate >= lastFourteenDays).OrderBy(item => item.LocalDate).ToArray();
        return new AgencyDashboardResult(todaySales?.TotalAmount ?? 0m, monthSales, todaySales?.IssuedTickets ?? 0,
            average, salesByChannel, chartRows, upcoming, alerts);
    }

    private static DateTimeOffset ToUtc(DateTime localDateTime) =>
        new(TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localDateTime, DateTimeKind.Unspecified), LimaZone), TimeSpan.Zero);

    private static TimeZoneInfo ResolveLimaZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("America/Lima"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time"); }
    }
}
