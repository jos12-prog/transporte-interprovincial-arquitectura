using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Application.UseCases;
using TransportPlatform.Modules.SalesPayments.Domain.Enums;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class CounterSalesQueryUseCaseTests
{
    private static readonly DateTimeOffset NowUtc = new(2026, 11, 27, 3, 30, 0, TimeSpan.Zero); // 22:30 del 26 en Lima.
    private static readonly Guid AgencyId = Guid.NewGuid();
    private static readonly Guid AgentId = Guid.NewGuid();

    [Fact]
    public async Task DeparturesDefaultToCurrentDateInLimaAndReturnNextDepartureSummary()
    {
        var repository = new FakeReadRepository();
        var useCase = new GetCounterDeparturesUseCase(repository, new FixedTimeProvider(NowUtc));

        var result = await useCase.ExecuteAsync(AgencyId, Actor());

        Assert.Equal(new DateOnly(2026, 11, 26), repository.DepartureDate);
        Assert.Equal(AgencyId, repository.DepartureAgencyId);
        Assert.Equal(AgentId, repository.DepartureAgentId);
        Assert.Equal(NowUtc.AddHours(1), result.Summary.NextDepartureAtUtc);
    }

    [Fact]
    public async Task DeparturesAcceptExplicitDateAndRejectAgencyOutsideToken()
    {
        var repository = new FakeReadRepository();
        var useCase = new GetCounterDeparturesUseCase(repository, new FixedTimeProvider(NowUtc));
        await useCase.ExecuteAsync(AgencyId, Actor(), new DateOnly(2026, 11, 30));
        Assert.Equal(new DateOnly(2026, 11, 30), repository.DepartureDate);

        await Assert.ThrowsAsync<CounterSaleConflictException>(() => useCase.ExecuteAsync(Guid.NewGuid(), Actor()));
    }

    [Fact]
    public async Task OperationsForceCurrentAgentAndCalculateDailyTotalsByMethod()
    {
        var repository = new FakeReadRepository();
        var useCase = new GetCounterSalesUseCase(repository, new FixedTimeProvider(NowUtc));

        var result = await useCase.ExecuteAsync(AgencyId, Actor(), status: "Issued", method: PaymentMethod.Cash);

        Assert.Equal(new DateOnly(2026, 11, 26), repository.SalesQuery!.Date);
        Assert.Equal(AgentId, repository.SalesQuery.AgentUserId);
        Assert.Equal(AgencyId, repository.SalesQuery.AgencyId);
        Assert.Equal("Issued", repository.SalesQuery.Status);
        Assert.Equal(PaymentMethod.Cash, repository.SalesQuery.Method);
        Assert.Equal(80m, result.TotalSold);
        Assert.Equal(2, result.TicketsIssued);
        Assert.Equal(80m, result.TotalsByMethod[PaymentMethod.Cash]);
    }

    [Fact]
    public async Task OperationsCanUseExplicitDateAndRejectUnauthorizedRole()
    {
        var repository = new FakeReadRepository();
        var useCase = new GetCounterSalesUseCase(repository, new FixedTimeProvider(NowUtc));
        await useCase.ExecuteAsync(AgencyId, Actor(), new DateOnly(2026, 12, 1));
        Assert.Equal(new DateOnly(2026, 12, 1), repository.SalesQuery!.Date);

        await Assert.ThrowsAsync<CounterSaleConflictException>(() => useCase.ExecuteAsync(AgencyId, Actor("super_admin")));
    }

    private static CounterSaleActor Actor(string role = "agent") => new(AgentId, Guid.NewGuid(), role, new HashSet<Guid> { AgencyId });

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class FakeReadRepository : ICounterSalesReadRepository
    {
        public DateOnly? DepartureDate { get; private set; }
        public Guid? DepartureAgencyId { get; private set; }
        public Guid? DepartureAgentId { get; private set; }
        public CounterSalesQuery? SalesQuery { get; private set; }

        public Task<(IReadOnlyList<CounterDeparture> Departures, CounterSalesSummary Summary)> GetDeparturesAsync(
            Guid agencyId, Guid agentUserId, DateOnly date, CancellationToken cancellationToken = default)
        {
            DepartureDate = date;
            DepartureAgencyId = agencyId;
            DepartureAgentId = agentUserId;
            var next = NowUtc.AddHours(1);
            IReadOnlyList<CounterDeparture> departures = [new(Guid.NewGuid(), "Ayacucho", "Huanta", next, next.AddHours(1), "Toyota Avanza", "Avanza", 40m, "PEN", 1, 5, 6, false)];
            return Task.FromResult((departures, new CounterSalesSummary(80m, "PEN", 2, new Dictionary<PaymentMethod, decimal> { [PaymentMethod.Cash] = 80m }, next)));
        }

        public Task<IReadOnlyList<CounterSaleListItem>> GetSalesAsync(CounterSalesQuery query, CancellationToken cancellationToken = default)
        {
            SalesQuery = query;
            IReadOnlyList<CounterSaleListItem> sales = [new(Guid.NewGuid(), "RA-V000001", NowUtc, "Ana Pérez", Guid.NewGuid(), NowUtc.AddHours(1), "Huanta", [1, 2], PaymentMethod.Cash, 80m, "PEN", "Issued")];
            return Task.FromResult(sales);
        }

        public Task<CounterSaleDetail?> GetSaleAsync(Guid saleId, Guid agencyId, Guid agentUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult<CounterSaleDetail?>(null);
    }
}
