using Microsoft.EntityFrameworkCore;
using TransportPlatform.Modules.Reservations.Infrastructure.Persistence;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Domain.Enums;
using TransportPlatform.Modules.SalesPayments.Domain.Entities;
using TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence;
using TransportPlatform.Modules.TransportScheduling.Infrastructure.Persistence;
using TransportPlatform.Shared.Contracts.Modules;

namespace TransportPlatform.Host;

public sealed class EfCounterSaleTripReader(TransportSchedulingDbContext scheduling) : ICounterSaleTripReader
{
    public async Task<CounterSaleTripSnapshot?> GetTripAsync(Guid tripId, CancellationToken cancellationToken = default)
    {
        var trip = await scheduling.Trips.AsNoTracking().SingleOrDefaultAsync(item => item.Id == tripId, cancellationToken);
        return trip is null ? null : new CounterSaleTripSnapshot(trip.Id, trip.CompanyId, trip.AgencyId,
            trip.DepartureAtUtc, trip.Price, trip.Currency,
            trip.Status == TransportPlatform.Modules.TransportScheduling.Domain.Entities.TripStatus.Scheduled,
            trip.OriginCitySnapshot, trip.DestinationCitySnapshot, trip.ArrivalAtUtc);
    }
}

public sealed class EfCounterSalesReadRepository(
    SalesPaymentsDbContext sales,
    ReservationsDbContext reservations,
    TransportSchedulingDbContext scheduling,
    IReservationsApi seatAvailabilityApi,
    IReservationsCounterSalesApi reservationsApi,
    TimeProvider timeProvider) : ICounterSalesReadRepository
{
    private static readonly TimeZoneInfo LimaTimeZone = ResolveLimaTimeZone();

    public async Task<(IReadOnlyList<CounterDeparture> Departures, CounterSalesSummary Summary)> GetDeparturesAsync(
        Guid agencyId, Guid agentUserId, DateOnly date, CancellationToken cancellationToken = default)
    {
        var (fromUtc, toUtc) = GetUtcDay(date);
        var trips = await scheduling.Trips.AsNoTracking().Where(item => item.AgencyId == agencyId &&
                item.DepartureAtUtc >= fromUtc && item.DepartureAtUtc < toUtc)
            .OrderBy(item => item.DepartureAtUtc).ToArrayAsync(cancellationToken);
        var tripIds = trips.Select(item => item.Id).ToArray();
        var available = await seatAvailabilityApi.GetAvailableSeatCountsAsync(tripIds, cancellationToken);
        var capacity = await reservations.TripSeats.AsNoTracking().Where(item => tripIds.Contains(item.TripId))
            .GroupBy(item => item.TripId).Select(group => new { TripId = group.Key, Capacity = group.Count() })
            .ToDictionaryAsync(item => item.TripId, item => item.Capacity, cancellationToken);
        var departures = trips.Select(trip =>
        {
            var total = capacity.GetValueOrDefault(trip.Id);
            var free = available.GetValueOrDefault(trip.Id);
            return new CounterDeparture(trip.Id, trip.OriginCitySnapshot, trip.DestinationCitySnapshot, trip.DepartureAtUtc, trip.ArrivalAtUtc,
                trip.VehicleDisplayNameSnapshot, trip.VehicleModelNameSnapshot, trip.Price, trip.Currency,
                Math.Max(0, total - free), free, total,
                trip.Status == TransportPlatform.Modules.TransportScheduling.Domain.Entities.TripStatus.Cancelled);
        }).ToArray();

        var salesForDay = await sales.Sales.AsNoTracking().Include(item => item.Payment)
            .Where(item => item.AgencyId == agencyId && item.AgentUserId == agentUserId &&
                item.CreatedAtUtc >= fromUtc && item.CreatedAtUtc < toUtc)
            .ToArrayAsync(cancellationToken);
        var totals = salesForDay.GroupBy(item => item.Payment.Method).ToDictionary(group => group.Key, group => group.Sum(item => item.TotalAmount));
        var summary = new CounterSalesSummary(salesForDay.Sum(item => item.TotalAmount), "PEN", salesForDay.Sum(item => item.SeatCount), totals,
            departures.FirstOrDefault(item => !item.IsCancelled && item.DepartureAtUtc > timeProvider.GetUtcNow())?.DepartureAtUtc);
        return (departures, summary);
    }

    public async Task<IReadOnlyList<CounterSaleListItem>> GetSalesAsync(CounterSalesQuery query, CancellationToken cancellationToken = default)
    {
        var (fromUtc, toUtc) = GetUtcDay(query.Date);
        IQueryable<Sale> salesQuery = sales.Sales.AsNoTracking().Include(item => item.Payment)
            .Where(item => item.AgencyId == query.AgencyId && item.AgentUserId == query.AgentUserId &&
                item.CreatedAtUtc >= fromUtc && item.CreatedAtUtc < toUtc);
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            if (!Enum.TryParse<SaleStatus>(query.Status, true, out var status) || !Enum.IsDefined(status))
            {
                return Array.Empty<CounterSaleListItem>();
            }

            salesQuery = salesQuery.Where(item => item.Status == status);
        }
        if (query.Method is not null)
        {
            salesQuery = salesQuery.Where(item => item.Payment.Method == query.Method.Value);
        }

        var rows = await salesQuery.OrderByDescending(item => item.CreatedAtUtc).ToArrayAsync(cancellationToken);
        var tripIds = rows.Select(item => item.TripId).Distinct().ToArray();
        var trips = await scheduling.Trips.AsNoTracking().Where(item => tripIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, item => new { item.DestinationCitySnapshot, item.DepartureAtUtc }, cancellationToken);
        var list = new List<CounterSaleListItem>(rows.Length);
        foreach (var sale in rows)
        {
            var passengers = await reservationsApi.GetCounterReservationSummaryAsync(sale.ReservationId, cancellationToken);
            var firstPassenger = passengers?.Seats.FirstOrDefault()?.PassengerFullName ?? "Pasajero";
            var seatNumbers = passengers?.Seats.Select(item => item.SeatNumber).Order().ToArray() ?? [];
            var trip = trips.GetValueOrDefault(sale.TripId);
            list.Add(new CounterSaleListItem(sale.Id, sale.Code, sale.CreatedAtUtc, firstPassenger,
                sale.TripId, trip?.DepartureAtUtc ?? default, trip?.DestinationCitySnapshot ?? string.Empty, seatNumbers,
                sale.Payment.Method, sale.TotalAmount, sale.Currency, sale.Status.ToString()));
        }
        return list;
    }

    public async Task<CounterSaleDetail?> GetSaleAsync(Guid saleId, Guid agencyId, Guid agentUserId, CancellationToken cancellationToken = default)
    {
        var sale = await sales.Sales.AsNoTracking().Include(item => item.Payment)
            .SingleOrDefaultAsync(item => item.Id == saleId && item.AgencyId == agencyId && item.AgentUserId == agentUserId, cancellationToken);
        if (sale is null) return null;
        var items = await GetSalesAsync(new CounterSalesQuery(agencyId, agentUserId,
            DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(sale.CreatedAtUtc, LimaTimeZone).DateTime), sale.Status.ToString(), sale.Payment.Method), cancellationToken);
        var row = items.SingleOrDefault(item => item.SaleId == sale.Id);
        var passenger = await reservationsApi.GetCounterReservationSummaryAsync(sale.ReservationId, cancellationToken);
        var tickets = passenger?.Seats.Select(item => new CounterSaleTicketResult(item.ReservationSeatId, item.SeatNumber,
            item.TicketCode, "Issued", item.PassengerFirstNames, item.PassengerLastNames, item.PassengerDni, item.Floor)).ToArray() ?? [];
        var result = new CounterSaleResult(sale.Id, sale.Code, sale.TripId, sale.AgencyId,
            sale.AgentUserId ?? throw new InvalidOperationException("A counter sale must have an agent."),
            sale.UnitPrice, sale.SeatCount, sale.TotalAmount, sale.Currency, sale.Payment.Method,
            sale.Payment.AmountReceived, sale.Payment.Change, sale.Status.ToString(), sale.CreatedAtUtc, tickets);
        return new CounterSaleDetail(result, row is null ? [] : [row]);
    }

    private static (DateTimeOffset Start, DateTimeOffset End) GetUtcDay(DateOnly date)
    {
        var startLocal = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var endLocal = date.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return (new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(startLocal, LimaTimeZone), TimeSpan.Zero),
            new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(endLocal, LimaTimeZone), TimeSpan.Zero));
    }

    private static TimeZoneInfo ResolveLimaTimeZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("America/Lima"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time"); }
    }
}
