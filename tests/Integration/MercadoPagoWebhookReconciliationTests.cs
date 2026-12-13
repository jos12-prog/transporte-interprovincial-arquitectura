using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Application.UseCases;
using TransportPlatform.Modules.SalesPayments.Domain.Entities;
using TransportPlatform.Modules.SalesPayments.Domain.Enums;
using TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence;
using TransportPlatform.Shared.Contracts.Modules;
using TransportPlatform.Shared.Contracts.Reservations;
using Xunit;

namespace TransportPlatform.Integration.Tests;

public sealed class MercadoPagoWebhookReconciliationTests
{
    [Fact]
    public async Task LateApprovalWithUnavailableReservationIsRefundedAndPersisted()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16").Build();
        await postgres.StartAsync();
        await using var db = CreateDb(postgres.GetConnectionString());
        await db.Database.MigrateAsync();
        var reservationId = Guid.NewGuid(); var passengerId = Guid.NewGuid(); var requestId = Guid.NewGuid();
        var payment = Payment.CreateOnlineAttempt(reservationId, passengerId, requestId, 42m, DateTimeOffset.UtcNow);
        payment.RecordPendingProviderIds("ord_late", "pay_late");
        db.Payments.Add(payment); await db.SaveChangesAsync();
        var gateway = new FakeGateway();
        gateway.Orders["ord_late"] = new ProviderCharge("ord_late", "pay_late", PaymentProviderOutcome.Approved);
        var reservations = new FakeReservationsApi(Summary(reservationId, passengerId, "Expired")) { CannotConfirm = true };
        var attempts = new EfOnlinePaymentAttemptRepository(db);
        var reconcile = new ReconcileOnlinePaymentUseCase(reservations, attempts, gateway,
            new FakeApproval { CannotConfirm = reservations.CannotConfirm }, TimeProvider.System);

        await Assert.ThrowsAsync<OnlinePaymentConflictException>(() => reconcile.ExecuteAsync(reservationId, passengerId, requestId));
        Assert.Equal(PaymentStatus.Refunded, (await attempts.FindByIdAsync(payment.Id))!.Status);
        Assert.Contains("ord_late", gateway.Refunded);
        Assert.Equal(1, gateway.RefundCount);
    }

    [Fact]
    public async Task RepeatedWebhookQueriesPersistedOrderAndDoesNotDuplicateApproval()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16").Build();
        await postgres.StartAsync();
        await using var db = CreateDb(postgres.GetConnectionString());
        await db.Database.MigrateAsync();
        var reservationId = Guid.NewGuid(); var passengerId = Guid.NewGuid(); var requestId = Guid.NewGuid();
        var payment = Payment.CreateOnlineAttempt(reservationId, passengerId, requestId, 42m, DateTimeOffset.UtcNow);
        payment.RecordPendingProviderIds("ord_persisted", "pay_persisted");
        db.Payments.Add(payment); await db.SaveChangesAsync();
        var gateway = new FakeGateway();
        gateway.Orders["ord_persisted"] = new ProviderCharge("ord_persisted", "pay_persisted", PaymentProviderOutcome.Approved);
        var approval = new FakeApproval();
        var attempts = new EfOnlinePaymentAttemptRepository(db);
        var reconcile = new ReconcileOnlinePaymentUseCase(new FakeReservationsApi(Summary(reservationId, passengerId, "Held")),
            attempts, gateway, approval, TimeProvider.System);
        var webhook = new ReconcileMercadoPagoWebhookUseCase(attempts, reconcile);

        Assert.Equal("Pending", (await webhook.ExecuteAsync("pay_unknown")).Status);
        var first = await webhook.ExecuteAsync("pay_persisted");
        var repeated = await webhook.ExecuteAsync("pay_persisted");
        Assert.Equal("Approved", first.Status);
        Assert.Equal(first, repeated);
        Assert.Equal(1, gateway.LookupCount);
        Assert.Equal(1, approval.CompletedCount);
        Assert.Equal(PaymentStatus.Approved, (await attempts.FindByIdAsync(payment.Id))!.Status);
    }

    private static SalesPaymentsDbContext CreateDb(string connectionString) => new(new DbContextOptionsBuilder<SalesPaymentsDbContext>()
        .UseNpgsql(connectionString, provider => provider.MigrationsHistoryTable("__EFMigrationsHistory", "sales_payments")).Options);
    private static OnlineReservationPaymentSummary Summary(Guid reservation, Guid passenger, string status) =>
        new(reservation, passenger, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), status,
            DateTimeOffset.UtcNow.AddMinutes(10), 1, 42m, "passenger@example.test", true, true);

    private sealed class FakeGateway : IPaymentGateway
    {
        public Dictionary<string, ProviderCharge> Orders { get; } = [];
        public HashSet<string> Refunded { get; } = [];
        public int LookupCount { get; private set; }
        public int RefundCount { get; private set; }
        public Task<ProviderCharge> CreateChargeAsync(CreateChargeCommand command, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ProviderCharge("ord_new", "pay_new", PaymentProviderOutcome.Approved));
        public Task<ProviderCharge?> GetOrderAsync(string orderId, CancellationToken cancellationToken = default)
        { LookupCount++; Orders.TryGetValue(orderId, out var result); return Task.FromResult(result); }
        public Task<ProviderCharge?> SearchOrderAsync(Guid paymentId, DateTimeOffset createdAtUtc, CancellationToken cancellationToken = default)
        { LookupCount++; return Task.FromResult(Orders.Values.SingleOrDefault(order => order.OrderId == $"ord_{paymentId:N}")); }
        public Task RefundAsync(ProviderRefund refund, CancellationToken cancellationToken = default)
        { RefundCount++; Refunded.Add(refund.OrderId); return Task.CompletedTask; }
    }
    private sealed class FakeApproval : IOnlinePaymentApprovalCoordinator
    {
        private readonly HashSet<Guid> _completed = [];
        public int CompletedCount { get; private set; }
        public bool CannotConfirm { get; init; }
        public Task CompleteApprovedPaymentAsync(Payment payment, CancellationToken cancellationToken = default)
        {
            // Igual que OnlinePaymentApprovalCoordinator: un conflicto de reservas se informa como OnlinePaymentConflictException.
            if (CannotConfirm) throw new OnlinePaymentConflictException("La reserva del pago no está disponible para emitir pasajes.");
            if (_completed.Add(payment.Id)) CompletedCount++;
            return Task.CompletedTask;
        }
    }
    private sealed class FakeReservationsApi(OnlineReservationPaymentSummary summary) : IReservationsOnlinePaymentsApi
    {
        public bool CannotConfirm { get; init; }
        public Task<OnlineReservationPaymentSummary?> GetOwnedPaymentReservationAsync(Guid reservationId, Guid passengerUserId,
            CancellationToken cancellationToken = default) => Task.FromResult<OnlineReservationPaymentSummary?>(reservationId == summary.ReservationId && passengerUserId == summary.PassengerUserId ? summary : null);
        public Task<IReadOnlyList<OnlinePassengerReservationSummary>> GetPassengerReservationsAsync(Guid passengerUserId,
            CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<OnlinePassengerReservationSummary>>([]);
        public Task<OnlinePassengerTicketPdfDetails?> GetOwnedPassengerTicketPdfDetailsAsync(Guid passengerUserId, string ticketCode,
            CancellationToken cancellationToken = default) => Task.FromResult<OnlinePassengerTicketPdfDetails?>(null);
        public Task<OnlineReservationTicketsDetails?> GetOwnedReservationTicketsAsync(Guid passengerUserId, Guid reservationId,
            CancellationToken cancellationToken = default) => Task.FromResult<OnlineReservationTicketsDetails?>(null);
        public Task<ConfirmedOnlineReservation> ConfirmOwnedReservationAsync(ConfirmOnlineReservationRequest request,
            CancellationToken cancellationToken = default) => CannotConfirm
            ? throw new TransportPlatform.Modules.Reservations.Application.Contracts.ReservationConflictException("Reservation seats unavailable.")
            : Task.FromResult(new ConfirmedOnlineReservation(request.ReservationId, [], []));
        public Task<bool> ReleaseOwnedReservationAsync(ReleaseOnlineReservationRequest request, CancellationToken cancellationToken = default) => Task.FromResult(false);
    }
}
