using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Application.UseCases;
using TransportPlatform.Modules.SalesPayments.Domain.Enums;
using TransportPlatform.Shared.Contracts.Modules;
using TransportPlatform.Shared.Contracts.Reservations;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class CreateCounterSaleUseCaseTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 27, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task CreatesSaleUsingTripSnapshotPriceAndTenantScope()
    {
        var coordinator = new FakeCoordinator();
        var useCase = CreateUseCase(coordinator);
        var request = Request(PaymentMethod.Cash, amountReceived: 100m);

        var result = await useCase.ExecuteAsync(AgencyId, Actor(), request);

        Assert.Same(coordinator.Result, result);
        Assert.Equal(AgencyId, coordinator.CreatedAgencyId);
        Assert.Equal(CompanyId, coordinator.CreatedCompanyId);
        Assert.Equal(AgentId, coordinator.CreatedAgentId);
        Assert.Equal(2, coordinator.CreatedRequest!.TripSeatIds.Count);
        Assert.Equal("Ana", coordinator.CreatedRequest.Passengers[0].FirstNames);
        Assert.False(coordinator.CreatedRequest.WhatsappConsent);
    }

    [Fact]
    public async Task PreservesExplicitWhatsappConsentOnCounterSaleRequest()
    {
        var coordinator = new FakeCoordinator();
        await CreateUseCase(coordinator).ExecuteAsync(AgencyId, Actor(), Request(whatsappConsent: true));

        Assert.True(coordinator.CreatedRequest!.WhatsappConsent);
    }

    [Fact]
    public async Task RejectsEmptyClientRequestIdAndInvalidSeatCount()
    {
        var useCase = CreateUseCase();
        await Assert.ThrowsAsync<CounterSaleValidationException>(() => useCase.ExecuteAsync(AgencyId, Actor(), Request(clientRequestId: Guid.Empty)));
        await Assert.ThrowsAsync<CounterSaleValidationException>(() => useCase.ExecuteAsync(AgencyId, Actor(), Request(seatIds: [])));
        await Assert.ThrowsAsync<CounterSaleValidationException>(() => useCase.ExecuteAsync(AgencyId, Actor(), Request(seatIds: Enumerable.Range(0, 11).Select(_ => Guid.NewGuid()).ToArray())));
    }

    [Fact]
    public async Task RequiresUniqueSeatsAndOnePassengerPerSeat()
    {
        var useCase = CreateUseCase();
        var oneSeat = Guid.NewGuid();
        await Assert.ThrowsAsync<CounterSaleValidationException>(() => useCase.ExecuteAsync(AgencyId, Actor(), Request(seatIds: [oneSeat, oneSeat])));
        await Assert.ThrowsAsync<CounterSaleValidationException>(() => useCase.ExecuteAsync(AgencyId, Actor(), Request(passengers: [])));
    }

    [Theory]
    [InlineData("1234567", "987654321")]
    [InlineData("12345678", "887654321")]
    public async Task RejectsInvalidPassengerData(string dni, string phone)
    {
        var useCase = CreateUseCase();
        var request = Request(passengers: [new CounterSalePassengerInput(dni, "Ana", "Pérez", phone), new CounterSalePassengerInput("12345678", "Luis", "Díaz", "987654321")]);

        await Assert.ThrowsAsync<CounterSaleValidationException>(() => useCase.ExecuteAsync(AgencyId, Actor(), request));
    }

    [Fact]
    public async Task AllowsOptionalDniButRejectsMissingPhone()
    {
        var coordinator = new FakeCoordinator();
        var useCase = CreateUseCase(coordinator);
        var passengersWithoutDni = new[] { new CounterSalePassengerInput(null, "Ana", "Pérez", "987654321") };
        var accepted = Request(seatIds: [Guid.NewGuid()], passengers: passengersWithoutDni);
        await useCase.ExecuteAsync(AgencyId, Actor(), accepted);
        Assert.Null(coordinator.CreatedRequest!.Passengers[0].Dni);

        var missingPhone = Request(seatIds: [Guid.NewGuid()], passengers: [new CounterSalePassengerInput(null, "Ana", "Pérez", null!)]);
        await Assert.ThrowsAsync<CounterSaleValidationException>(() => useCase.ExecuteAsync(AgencyId, Actor(), missingPhone));
    }

    [Fact]
    public async Task RejectsInsufficientCashBeforeCoordinatorCreatesSale()
    {
        var coordinator = new FakeCoordinator();
        var useCase = CreateUseCase(coordinator);

        await Assert.ThrowsAsync<CounterSaleValidationException>(() => useCase.ExecuteAsync(AgencyId, Actor(), Request(PaymentMethod.Cash, amountReceived: 79.99m)));
        Assert.Null(coordinator.CreatedRequest);
    }

    [Fact]
    public async Task RejectsUnauthorizedAgencyAndNonSellingRole()
    {
        var useCase = CreateUseCase();
        await Assert.ThrowsAsync<CounterSaleConflictException>(() => useCase.ExecuteAsync(Guid.NewGuid(), Actor(), Request()));
        await Assert.ThrowsAsync<CounterSaleConflictException>(() => useCase.ExecuteAsync(AgencyId, Actor(role: "super_admin"), Request()));
    }

    [Fact]
    public async Task RejectsTripFromAnotherAgencyOrAlreadyDepartedTrip()
    {
        var foreignAgencyUseCase = CreateUseCase(trip: TripSnapshot(agencyId: Guid.NewGuid()));
        await Assert.ThrowsAsync<CounterSaleConflictException>(() => foreignAgencyUseCase.ExecuteAsync(AgencyId, Actor(), Request()));

        var departedUseCase = CreateUseCase(trip: TripSnapshot(departureAt: Now));
        await Assert.ThrowsAsync<CounterSaleConflictException>(() => departedUseCase.ExecuteAsync(AgencyId, Actor(), Request()));
    }

    [Fact]
    public async Task ReturnsExistingSaleForSameAgencyAndClientRequestIdWithoutCreatingAnother()
    {
        var coordinator = new FakeCoordinator { Existing = new CounterSaleResult(Guid.NewGuid(), "RA-V000001", TripId, AgencyId, AgentId,
            40m, 2, 80m, "PEN", PaymentMethod.Cash, 100m, 20m, "Issued", Now, []) };
        var useCase = CreateUseCase(coordinator, trip: null);

        var result = await useCase.ExecuteAsync(AgencyId, Actor(), Request(seatIds: [], passengers: []));

        Assert.Same(coordinator.Existing, result);
        Assert.Null(coordinator.CreatedRequest);
    }

    [Fact]
    public async Task ValidatesOperationCodeForNonCashPayments()
    {
        var useCase = CreateUseCase();
        await Assert.ThrowsAsync<CounterSaleValidationException>(() => useCase.ExecuteAsync(AgencyId, Actor(), Request(PaymentMethod.Pos, operationCode: "123")));
    }

    private static CreateCounterSaleUseCase CreateUseCase(FakeCoordinator? coordinator = null, CounterSaleTripSnapshot? trip = null) =>
        new(coordinator ?? new FakeCoordinator(), new FakeTripReader(trip ?? TripSnapshot()), new FakeReservationsApi(), new FixedTimeProvider(Now));

    private static CounterSaleActor Actor(string role = "agent") => new(AgentId, CompanyId, role, new HashSet<Guid> { AgencyId });

    private static CreateCounterSaleRequest Request(
        PaymentMethod method = PaymentMethod.Cash,
        decimal? amountReceived = 100m,
        string? operationCode = null,
        Guid? clientRequestId = null,
        Guid[]? seatIds = null,
        IReadOnlyList<CounterSalePassengerInput>? passengers = null,
        bool whatsappConsent = false) => new(
            clientRequestId ?? Guid.NewGuid(), TripId, seatIds ?? [Guid.NewGuid(), Guid.NewGuid()],
            passengers ?? [new("12345678", " Ana ", " Pérez ", "987654321"), new("87654321", "Luis", "Díaz", "987654321")],
            method, amountReceived, operationCode, whatsappConsent);

    private static CounterSaleTripSnapshot TripSnapshot(Guid? agencyId = null, DateTimeOffset? departureAt = null) =>
        new(TripId, CompanyId, agencyId ?? AgencyId, departureAt ?? Now.AddHours(1), 40m, "PEN", true);

    private static readonly Guid CompanyId = Guid.NewGuid();
    private static readonly Guid AgencyId = Guid.NewGuid();
    private static readonly Guid AgentId = Guid.NewGuid();
    private static readonly Guid TripId = Guid.NewGuid();

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class FakeReservationsApi : IReservationsCounterSalesApi
    {
        public Task<ConfirmedCounterReservation> ConfirmCounterReservationAsync(ConfirmCounterReservationRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("The coordinator owns reservation confirmation.");

        public Task<CounterReservationSummary?> GetCounterReservationSummaryAsync(Guid reservationId, CancellationToken cancellationToken = default) =>
            Task.FromResult<CounterReservationSummary?>(null);
    }

    private sealed class FakeTripReader(CounterSaleTripSnapshot? trip) : ICounterSaleTripReader
    {
        public Task<CounterSaleTripSnapshot?> GetTripAsync(Guid tripId, CancellationToken cancellationToken = default) => Task.FromResult(trip);
    }

    private sealed class FakeCoordinator : ICounterSaleTransactionCoordinator
    {
        public CounterSaleResult Result { get; } = new(Guid.NewGuid(), "RA-V000001", TripId, AgencyId, AgentId,
            40m, 2, 80m, "PEN", PaymentMethod.Cash, 100m, 20m, "Issued", Now, []);
        public CounterSaleResult? Existing { get; init; }
        public CreateCounterSaleRequest? CreatedRequest { get; private set; }
        public Guid CreatedCompanyId { get; private set; }
        public Guid CreatedAgencyId { get; private set; }
        public Guid CreatedAgentId { get; private set; }

        public Task<CounterSaleResult?> FindExistingAsync(Guid agencyId, Guid clientRequestId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Existing);

        public Task<CounterSaleResult> CreateAsync(Guid companyId, Guid agencyId, Guid agentUserId, CreateCounterSaleRequest request,
            IReservationsCounterSalesApi reservationsApi, CancellationToken cancellationToken = default)
        {
            CreatedCompanyId = companyId;
            CreatedAgencyId = agencyId;
            CreatedAgentId = agentUserId;
            CreatedRequest = request;
            return Task.FromResult(Result);
        }
    }
}
