namespace TransportPlatform.Shared.Contracts.Administration;

public sealed record AgencyDashboardTrip(Guid CompanyId, Guid AgencyId, Guid TripId, string Origin, string Destination,
    string VehicleName, string VehicleModelName, DateTimeOffset DepartureAtUtc);
public sealed record AgencyDashboardOccupancy(Guid TripId, int Capacity, int ConfirmedSeats);
public sealed record AgencyDashboardChannelAmount(string Channel, decimal Amount);
public sealed record AgencyDashboardSalesDay(DateOnly LocalDate, decimal TotalAmount, int IssuedTickets,
    IReadOnlyList<AgencyDashboardChannelAmount> Channels);
public sealed record AgencyDashboardTripItem(Guid TripId, string Origin, string Destination, string VehicleName,
    string VehicleModelName, DateTimeOffset DepartureAtUtc, int Capacity, int ConfirmedSeats, decimal OccupancyPercent);
public sealed record AgencyDashboardAlert(Guid TripId, string Destination, DateTimeOffset DepartureAtUtc,
    int ConfirmedSeats, int Capacity, decimal OccupancyPercent);
public sealed record AgencyDashboardResult(decimal SalesToday, decimal SalesThisMonth, int TicketsIssuedToday,
    decimal AverageUpcomingOccupancy, IReadOnlyList<AgencyDashboardChannelAmount> SalesByChannelToday,
    IReadOnlyList<AgencyDashboardSalesDay> SalesByDay, IReadOnlyList<AgencyDashboardTripItem> UpcomingTrips,
    IReadOnlyList<AgencyDashboardAlert> Alerts);

public interface IAgencyDashboardTripsApi
{
    Task<IReadOnlyList<AgencyDashboardTrip>> GetUpcomingTripsAsync(Guid companyId, Guid agencyId,
        DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken cancellationToken = default);
}

public interface IAgencyDashboardReservationsApi
{
    Task<IReadOnlyList<AgencyDashboardOccupancy>> GetConfirmedOccupancyAsync(Guid companyId, Guid agencyId,
        IReadOnlyCollection<Guid> tripIds, CancellationToken cancellationToken = default);
}

public interface IAgencyDashboardSalesApi
{
    Task<IReadOnlyList<AgencyDashboardSalesDay>> GetSalesByDayAsync(Guid companyId, Guid agencyId,
        DateOnly fromDateLima, DateOnly toDateLima, CancellationToken cancellationToken = default);
}
