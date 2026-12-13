using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Application.UseCases;
using TransportPlatform.Modules.SalesPayments.Application.Formatting;
using TransportPlatform.Modules.SalesPayments.Domain.Entities;
using TransportPlatform.Modules.SalesPayments.Domain.Enums;
using TransportPlatform.Shared.Contracts.Modules;
using TransportPlatform.Shared.Contracts.Reservations;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class OnlinePaymentUseCaseTests
{
    [Theory]
    [InlineData("Avanza", "av anza", "Avanza")]
    [InlineData("Toyota Avanza", "Avanza", "Toyota Avanza · Avanza")]
    [InlineData("Toyota Avanza", "", "Toyota Avanza")]
    public void TicketVehicleLabelAddsOnlyADistinctModel(string visible, string model, string expected) =>
        Assert.Equal(expected, VehicleDisplayNameFormatter.Format(visible, model));

    private static readonly DateTimeOffset Now = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task DigitalTicketPdfRequiresOwnershipAndBuildsSingleTicketData()
    {
        var passengerId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var details = new OnlinePassengerTicketPdfDetails(reservationId, Guid.NewGuid(), Guid.NewGuid(), "Andes Express",
            "Ayacucho", "Huanta", Now.AddDays(1), "Toyota Avanza", "Avanza", "Terminal Huamanga", "RA-T000099",
            "Ana", "Quispe", null, 2, 1);
        var reservations = new FakeReservationsApi { TicketPdfDetails = details };
        var useCase = new GetDigitalTicketPdfUseCase(reservations, new FakeDigitalTicketPdfReadRepository("RA-V000099", 25m));

        var result = await useCase.ExecuteAsync(passengerId, details.TicketCode);

        Assert.NotNull(result);
        Assert.Equal("Andes Express", result.CompanyName);
        Assert.Equal("RA-V000099", result.SaleCode);
        var ticket = Assert.Single(result.Tickets);
        Assert.Equal("RA-T000099", ticket.Code);
        Assert.Equal(25m, ticket.Amount);
        Assert.Null(ticket.DocumentNumber);
    }

    [Fact]
    public async Task StartPaymentApprovesAndFinalizesOnce()
    {
        var setup = new Setup();
        setup.Gateway.CreateResult = new ProviderCharge("ord_approved", "pay_approved", PaymentProviderOutcome.Approved);

        var result = await setup.Start().ExecuteAsync(setup.ReservationId, setup.PassengerId, setup.RequestId, "tkn_test_approve");

        Assert.Equal("Approved", result.Status);
        Assert.Equal(1, setup.Gateway.CreateCalls);
        Assert.Equal(1, setup.Approval.Calls);
        Assert.Equal(PaymentStatus.Approved, Assert.Single(setup.Attempts.Items).Status);
    }

    [Fact]
    public async Task SameRequestIsIdempotentAndDoesNotCreateAnotherCharge()
    {
        var setup = new Setup();
        var existing = Payment.CreateOnlineAttempt(setup.ReservationId, setup.PassengerId, setup.RequestId, 48m, Now);
        existing.Reject("ord_declined", "pay_declined", "Tarjeta rechazada");
        setup.Attempts.Items.Add(existing);

        var result = await setup.Start().ExecuteAsync(setup.ReservationId, setup.PassengerId, setup.RequestId, "tkn_test_approve");

        Assert.Equal(existing.Id, result.PaymentId);
        Assert.Equal("Rejected", result.Status);
        Assert.Equal(0, setup.Gateway.CreateCalls);
    }

    [Fact]
    public async Task StartPaymentRejectsUnknownOwnerExpiredHoldAndMissingPassengerData()
    {
        var unknown = new Setup { NoReservation = true };
        await Assert.ThrowsAsync<OnlinePaymentNotFoundException>(() =>
            unknown.Start().ExecuteAsync(unknown.ReservationId, unknown.PassengerId, unknown.RequestId, "token"));

        var expired = new Setup();
        expired.Reservation = expired.Summary with { ExpiresAtUtc = Now.AddSeconds(29) };
        await Assert.ThrowsAsync<OnlinePaymentConflictException>(() =>
            expired.Start().ExecuteAsync(expired.ReservationId, expired.PassengerId, expired.RequestId, "token"));

        var incomplete = new Setup();
        incomplete.Reservation = incomplete.Summary with { PassengerDetailsComplete = false };
        await Assert.ThrowsAsync<OnlinePaymentConflictException>(() =>
            incomplete.Start().ExecuteAsync(incomplete.ReservationId, incomplete.PassengerId, incomplete.RequestId, "token"));
    }

    [Fact]
    public async Task StartPaymentRejectsDepartedOrUnscheduledTripBeforeCallingProvider()
    {
        var departed = new Setup();
        departed.Reservation = departed.Summary with { DepartureAtUtc = Now.AddSeconds(-1) };
        var error = await Assert.ThrowsAsync<OnlinePaymentConflictException>(() =>
            departed.Start().ExecuteAsync(departed.ReservationId, departed.PassengerId, departed.RequestId, "token"));
        Assert.Equal("El viaje ya partió o no está disponible.", error.Message);
        Assert.Equal(0, departed.Gateway.CreateCalls);

        var cancelled = new Setup();
        cancelled.Reservation = cancelled.Summary with { TripIsScheduled = false };
        await Assert.ThrowsAsync<OnlinePaymentConflictException>(() =>
            cancelled.Start().ExecuteAsync(cancelled.ReservationId, cancelled.PassengerId, cancelled.RequestId, "token"));
        Assert.Equal(0, cancelled.Gateway.CreateCalls);
    }

    [Fact]
    public async Task ProviderRejectionIsStoredAndTransportTimeoutRemainsPending()
    {
        var rejected = new Setup();
        rejected.Gateway.CreateResult = new ProviderCharge("ord_declined", "pay_declined", PaymentProviderOutcome.Rejected, "La tarjeta fue rechazada.");
        var rejectedResult = await rejected.Start().ExecuteAsync(rejected.ReservationId, rejected.PassengerId, rejected.RequestId, "token");
        Assert.Equal("Rejected", rejectedResult.Status);
        Assert.Equal("pay_declined", Assert.Single(rejected.Attempts.Items).ProviderPaymentId);

        var uncertain = new Setup();
        uncertain.Gateway.ThrowTimeout = true;
        var pendingResult = await uncertain.Start().ExecuteAsync(uncertain.ReservationId, uncertain.PassengerId, uncertain.RequestId, "token");
        Assert.Equal("Pending", pendingResult.Status);
        Assert.Equal(PaymentStatus.Pending, Assert.Single(uncertain.Attempts.Items).Status);
    }

    [Fact]
    public async Task ReconcileQueriesProviderAndRefundsIfApprovedReservationCanNoLongerBeConfirmed()
    {
        var setup = new Setup();
        setup.Reservation = setup.Summary with { Status = "Expired" };
        var payment = Payment.CreateOnlineAttempt(setup.ReservationId, setup.PassengerId, setup.RequestId, 48m, Now);
        payment.RecordPendingProviderIds("ord_late", "pay_late");
        setup.Attempts.Items.Add(payment);
        setup.Gateway.LookupResult = new ProviderCharge("ord_late", "pay_late", PaymentProviderOutcome.Approved);
        setup.Approval.Conflict = true;

        await Assert.ThrowsAsync<OnlinePaymentConflictException>(() =>
            setup.Reconcile().ExecuteAsync(setup.ReservationId, setup.PassengerId, setup.RequestId));

        Assert.Equal(PaymentStatus.Refunded, payment.Status);
        Assert.Equal(1, setup.Gateway.RefundCalls);
        Assert.Equal(1, setup.Approval.Calls);
    }

    [Fact]
    public async Task ReconcileRecoversUncertainOrderByLocalPaymentReferenceWithoutResendingCardToken()
    {
        var setup = new Setup();
        var pending = Payment.CreateOnlineAttempt(setup.ReservationId, setup.PassengerId, setup.RequestId, 48m, Now);
        Assert.True(await setup.Attempts.TryCreatePendingAsync(pending));
        setup.Gateway.LookupResult = new ProviderCharge("ord_recovered", "pay_recovered", PaymentProviderOutcome.Approved);

        var result = await setup.Reconcile().ExecuteAsync(setup.ReservationId, setup.PassengerId, setup.RequestId);

        Assert.Equal("Approved", result.Status);
        Assert.Equal("ord_recovered", pending.ProviderOrderId);
        Assert.Equal("pay_recovered", pending.ProviderPaymentId);
        Assert.Equal(1, setup.Gateway.LookupCalls);
        Assert.Equal(0, setup.Gateway.CreateCalls);
        Assert.Equal(1, setup.Approval.Calls);
    }

    [Fact]
    public async Task RefundLatePaymentRequiresItsPassengerAndAnExpiredReservation()
    {
        var setup = new Setup();
        setup.Reservation = setup.Summary with { Status = "Expired" };
        var payment = Payment.CreateOnlineAttempt(setup.ReservationId, setup.PassengerId, setup.RequestId, 48m, Now);
        payment.Approve("ord_refund", "pay_refund", Now);
        setup.Attempts.Items.Add(payment);
        var useCase = new RefundLateOnlinePaymentUseCase(setup.Reservations, setup.Attempts, setup.Gateway, setup.Time);

        await Assert.ThrowsAsync<OnlinePaymentNotFoundException>(() => useCase.ExecuteAsync(payment.Id, Guid.NewGuid()));
        await useCase.ExecuteAsync(payment.Id, setup.PassengerId);
        Assert.Equal(PaymentStatus.Refunded, payment.Status);
        Assert.Equal(1, setup.Gateway.RefundCalls);
    }

    [Fact]
    public async Task GetPassengerReservationsRequiresPassengerAndReturnsOnlyApiResults()
    {
        var setup = new Setup();
        setup.Reservations.PassengerReservations = [new OnlinePassengerReservationSummary(
            setup.ReservationId, Guid.NewGuid(), "Held", Now, Now.AddMinutes(10), [])];

        var results = await new GetPassengerReservationsUseCase(setup.Reservations).ExecuteAsync(setup.PassengerId);
        Assert.Single(results);
        await Assert.ThrowsAsync<OnlinePaymentValidationException>(() =>
            new GetPassengerReservationsUseCase(setup.Reservations).ExecuteAsync(Guid.Empty));
    }

    [Fact]
    public async Task WebhookUsesPersistedPaymentIdToQueryProviderAndRepeatedEventDoesNotQueryAgain()
    {
        var setup = new Setup();
        var payment = Payment.CreateOnlineAttempt(setup.ReservationId, setup.PassengerId, setup.RequestId, 48m, Now);
        payment.RecordPendingProviderIds("ord_verified", "pay_verified");
        setup.Attempts.Items.Add(payment);
        setup.Gateway.LookupResult = new ProviderCharge("ord_verified", "pay_verified", PaymentProviderOutcome.Approved);
        var webhook = new ReconcileMercadoPagoWebhookUseCase(setup.Attempts, setup.Reconcile());

        var first = await webhook.ExecuteAsync("pay_verified");
        var repeated = await webhook.ExecuteAsync("pay_verified");

        Assert.Equal("Approved", first.Status);
        Assert.Equal(first, repeated);
        Assert.Equal(1, setup.Gateway.LookupCalls);
        Assert.Equal(2, setup.Approval.Calls);
    }

    [Fact]
    public async Task WebhookWithMissingOrUnmappedChargeLeavesPaymentPending()
    {
        var setup = new Setup();
        var webhook = new ReconcileMercadoPagoWebhookUseCase(setup.Attempts, setup.Reconcile());

        var missingId = await webhook.ExecuteAsync(null);
        var unknownCharge = await webhook.ExecuteAsync("pay_not_local");

        Assert.Equal("Pending", missingId.Status);
        Assert.Equal("Pending", unknownCharge.Status);
        Assert.Equal(0, setup.Gateway.LookupCalls);
        Assert.Equal(0, setup.Approval.Calls);
    }

    private sealed class Setup
    {
        public Guid ReservationId { get; } = Guid.NewGuid();
        public Guid PassengerId { get; } = Guid.NewGuid();
        public Guid RequestId { get; } = Guid.NewGuid();
        public OnlineReservationPaymentSummary Summary => new(ReservationId, PassengerId, Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), "Held", Now.AddMinutes(10), 2, 48m, "passenger@example.test", true, true, Now.AddHours(1));
        public OnlineReservationPaymentSummary? Reservation { get; set; }
        public bool NoReservation { get; init; }
        public FakeReservationsApi Reservations { get; } = new();
        public FakeAttempts Attempts { get; } = new();
        public FakeGateway Gateway { get; } = new();
        public FakeApproval Approval { get; } = new();
        public FrozenTimeProvider Time { get; } = new();

        public Setup() => Reservations.SummaryFactory = (id, passenger) =>
            id == ReservationId && passenger == PassengerId && !NoReservation ? Reservation ?? Summary : null;

        public StartOnlinePaymentUseCase Start() => new(Reservations, Attempts, Gateway, Approval, Time);
        public ReconcileOnlinePaymentUseCase Reconcile() => new(Reservations, Attempts, Gateway, Approval, Time);
    }

    private sealed class FrozenTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class FakeReservationsApi : IReservationsOnlinePaymentsApi
    {
        public Func<Guid, Guid, OnlineReservationPaymentSummary?> SummaryFactory { get; set; } = (_, _) => null;
        public IReadOnlyList<OnlinePassengerReservationSummary> PassengerReservations { get; set; } = [];
        public OnlinePassengerTicketPdfDetails? TicketPdfDetails { get; set; }

        public Task<OnlineReservationPaymentSummary?> GetOwnedPaymentReservationAsync(Guid reservationId, Guid passengerUserId,
            CancellationToken cancellationToken = default) => Task.FromResult(SummaryFactory(reservationId, passengerUserId));

        public Task<IReadOnlyList<OnlinePassengerReservationSummary>> GetPassengerReservationsAsync(Guid passengerUserId,
            CancellationToken cancellationToken = default) => Task.FromResult(PassengerReservations);

        public Task<OnlinePassengerTicketPdfDetails?> GetOwnedPassengerTicketPdfDetailsAsync(Guid passengerUserId,
            string ticketCode, CancellationToken cancellationToken = default) => Task.FromResult(
                TicketPdfDetails?.TicketCode == ticketCode ? TicketPdfDetails : null);

        public Task<OnlineReservationTicketsDetails?> GetOwnedReservationTicketsAsync(Guid passengerUserId, Guid reservationId,
            CancellationToken cancellationToken = default) => Task.FromResult<OnlineReservationTicketsDetails?>(null);

        public Task<ConfirmedOnlineReservation> ConfirmOwnedReservationAsync(ConfirmOnlineReservationRequest request,
            CancellationToken cancellationToken = default) => throw new NotImplementedException();

        public Task<bool> ReleaseOwnedReservationAsync(ReleaseOnlineReservationRequest request,
            CancellationToken cancellationToken = default) => Task.FromResult(false);
    }

    private sealed class FakeDigitalTicketPdfReadRepository(string saleCode, decimal unitPrice) : IDigitalTicketPdfReadRepository
    {
        public Task<DigitalTicketSaleInfo?> GetSaleForTicketAsync(Guid passengerUserId, Guid reservationId,
            CancellationToken cancellationToken = default) => Task.FromResult<DigitalTicketSaleInfo?>(new(saleCode, unitPrice));
    }

    private sealed class FakeAttempts : IOnlinePaymentAttemptRepository
    {
        public List<Payment> Items { get; } = [];
        public Task<Payment?> FindByIdAsync(Guid paymentId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.SingleOrDefault(item => item.Id == paymentId));
        public Task<Payment?> FindByProviderOrderIdAsync(string orderId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.SingleOrDefault(item => item.ProviderOrderId == orderId));
        public Task<Payment?> FindByProviderPaymentIdAsync(string paymentId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.SingleOrDefault(item => item.ProviderPaymentId == paymentId));
        public Task<Payment?> FindByRequestAsync(Guid passengerUserId, Guid reservationId, Guid clientRequestId,
            CancellationToken cancellationToken = default) => Task.FromResult(Items.SingleOrDefault(item =>
                item.PassengerUserId == passengerUserId && item.ReservationId == reservationId && item.ClientRequestId == clientRequestId));
        public Task<Payment?> FindPendingForReservationAsync(Guid reservationId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.SingleOrDefault(item => item.ReservationId == reservationId && item.Status == PaymentStatus.Pending));
        public Task<bool> TryCreatePendingAsync(Payment payment, CancellationToken cancellationToken = default)
        {
            if (Items.Any(item => item.ReservationId == payment.ReservationId && item.Status == PaymentStatus.Pending)) return Task.FromResult(false);
            Items.Add(payment);
            return Task.FromResult(true);
        }
        public Task UpdateAsync(Payment payment, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeGateway : IPaymentGateway
    {
        public int CreateCalls { get; private set; }
        public int RefundCalls { get; private set; }
        public int LookupCalls { get; private set; }
        public bool ThrowTimeout { get; set; }
        public ProviderCharge CreateResult { get; set; } = new(null, null, PaymentProviderOutcome.Pending);
        public ProviderCharge? LookupResult { get; set; }
        public Task<ProviderCharge> CreateChargeAsync(CreateChargeCommand command, CancellationToken cancellationToken = default)
        {
            CreateCalls++;
            if (ThrowTimeout) throw new TaskCanceledException("timeout");
            return Task.FromResult(CreateResult);
        }
        public Task<ProviderCharge?> GetOrderAsync(string orderId, CancellationToken cancellationToken = default)
        {
            LookupCalls++;
            return Task.FromResult(LookupResult);
        }
        public Task<ProviderCharge?> SearchOrderAsync(Guid paymentId, DateTimeOffset createdAtUtc, CancellationToken cancellationToken = default)
        {
            LookupCalls++;
            return Task.FromResult(LookupResult);
        }
        public Task RefundAsync(ProviderRefund refund, CancellationToken cancellationToken = default)
        {
            RefundCalls++;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeApproval : IOnlinePaymentApprovalCoordinator
    {
        public int Calls { get; private set; }
        public bool Conflict { get; set; }
        public Task CompleteApprovedPaymentAsync(Payment payment, CancellationToken cancellationToken = default)
        {
            Calls++;
            if (Conflict) throw new OnlinePaymentConflictException("Seats are no longer available.");
            return Task.CompletedTask;
        }
    }
}
