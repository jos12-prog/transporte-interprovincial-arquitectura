using TransportPlatform.Modules.QueriesReports.Application.UseCases;
using TransportPlatform.Shared.Contracts.Administration;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class GetAgencyDashboardUseCaseTests
{
    [Fact]
    public async Task DashboardUsesPublicContractsFiltersScopeAndComposesSalesOccupancyAndAlerts()
    {
        var company = Guid.NewGuid();
        var agency = Guid.NewGuid();
        var foreignAgency = Guid.NewGuid();
        var now = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
        var tripRows = Enumerable.Range(0, 10).Select(index => new AgencyDashboardTrip(company, agency,
                Guid.NewGuid(), "Ayacucho", "Huanta", "Toyota Avanza", "Avanza", now.AddHours(index + 1)))
            .Append(new AgencyDashboardTrip(company, foreignAgency, Guid.NewGuid(), "Ayacucho", "Lima", "Bus", "Bus 1 piso", now.AddHours(1)))
            .ToArray();
        var occupancy = tripRows.Where(trip => trip.AgencyId == agency)
            .Select((trip, index) => new AgencyDashboardOccupancy(trip.TripId, 10, index < 3 ? 7 : 2)).ToArray();
        var daily = new[]
        {
            new AgencyDashboardSalesDay(new DateOnly(2026, 12, 1), 120m, 4,
                [new AgencyDashboardChannelAmount("Counter", 50m), new AgencyDashboardChannelAmount("Online", 70m)]),
            new AgencyDashboardSalesDay(new DateOnly(2026, 11, 30), 80m, 2, [])
        };
        var tripsApi = new DashboardTripsStub(tripRows);
        var reservationApi = new DashboardReservationsStub(occupancy);
        var salesApi = new DashboardSalesStub(daily);
        var useCase = new GetAgencyDashboardUseCase(tripsApi, reservationApi, salesApi, new FrozenTimeProvider(now));

        var result = await useCase.ExecuteAsync(company, agency);

        Assert.Equal(120m, result.SalesToday);
        Assert.Equal(120m, result.SalesThisMonth);
        Assert.Equal(4, result.TicketsIssuedToday);
        Assert.Equal(8, result.UpcomingTrips.Count);
        Assert.Equal(35m, result.AverageUpcomingOccupancy);
        Assert.Equal(3, result.Alerts.Count);
        Assert.DoesNotContain(result.UpcomingTrips, trip => trip.TripId == tripRows[^1].TripId);
        Assert.Equal(new DateOnly(2026, 12, 1), salesApi.FromDate);
        Assert.Equal(new DateOnly(2026, 12, 1), salesApi.ToDate);
        Assert.Equal((company, agency), salesApi.RequestedScope);
        Assert.Equal(10, reservationApi.RequestedTripCount);
    }

    private sealed class FrozenTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class DashboardTripsStub(IReadOnlyList<AgencyDashboardTrip> trips) : IAgencyDashboardTripsApi
    {
        public Guid RequestedAgency { get; private set; }
        public Task<IReadOnlyList<AgencyDashboardTrip>> GetUpcomingTripsAsync(Guid companyId, Guid agencyId,
            DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken cancellationToken = default)
        {
            RequestedAgency = agencyId;
            return Task.FromResult(trips);
        }
    }

    private sealed class DashboardReservationsStub(IReadOnlyList<AgencyDashboardOccupancy> occupancy) : IAgencyDashboardReservationsApi
    {
        public int RequestedTripCount { get; private set; }
        public Task<IReadOnlyList<AgencyDashboardOccupancy>> GetConfirmedOccupancyAsync(Guid companyId, Guid agencyId,
            IReadOnlyCollection<Guid> tripIds, CancellationToken cancellationToken = default)
        {
            RequestedTripCount = tripIds.Count;
            return Task.FromResult<IReadOnlyList<AgencyDashboardOccupancy>>(occupancy.Where(item => tripIds.Contains(item.TripId)).ToArray());
        }
    }

    private sealed class DashboardSalesStub(IReadOnlyList<AgencyDashboardSalesDay> days) : IAgencyDashboardSalesApi
    {
        public DateOnly FromDate { get; private set; }
        public DateOnly ToDate { get; private set; }
        public (Guid CompanyId, Guid AgencyId) RequestedScope { get; private set; }
        public Task<IReadOnlyList<AgencyDashboardSalesDay>> GetSalesByDayAsync(Guid companyId, Guid agencyId,
            DateOnly fromDateLima, DateOnly toDateLima, CancellationToken cancellationToken = default)
        {
            RequestedScope = (companyId, agencyId);
            FromDate = fromDateLima;
            ToDate = toDateLima;
            return Task.FromResult(days);
        }
    }
}
