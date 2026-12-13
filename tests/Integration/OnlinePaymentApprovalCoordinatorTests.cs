using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using TransportPlatform.Host;
using TransportPlatform.Modules.Reservations.Domain.Entities;
using TransportPlatform.Modules.Reservations.Domain.Enums;
using TransportPlatform.Modules.Reservations.Infrastructure.Persistence;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Domain.Entities;
using TransportPlatform.Modules.SalesPayments.Domain.Enums;
using TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence;
using TransportPlatform.Shared.Contracts.Modules;
using TransportPlatform.Shared.Contracts.Reservations;
using Xunit;

namespace TransportPlatform.Integration.Tests;

public sealed class OnlinePaymentApprovalCoordinatorTests
{
    [Fact]
    public async Task LateApprovalConfirmsExpiredReservationWhenSeatIsStillAvailable()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16").Build();
        await postgres.StartAsync();
        var connectionString = postgres.GetConnectionString();
        await using var sales = CreateSalesContext(connectionString);
        await using var reservations = CreateReservationsContext(connectionString);
        await sales.Database.MigrateAsync();
        await reservations.Database.MigrateAsync();
        var fixture = await SeedAsync(sales, reservations, connectionString);
        var reservation = await reservations.Reservations.Include(item => item.Seats).SingleAsync();
        var seat = await reservations.TripSeats.SingleAsync();
        reservation.Expire(DateTimeOffset.UtcNow.AddMinutes(11));
        seat.ReleaseHold();
        await reservations.SaveChangesAsync();

        var coordinator = new OnlinePaymentApprovalCoordinator(sales,
            new FakeOnlinePaymentsApi(reservations, fixture.Summary with { Status = "Expired" }),
            new OnlinePaymentTransactionCoordinator(sales, reservations), TimeProvider.System);

        await coordinator.CompleteApprovedPaymentAsync(fixture.Payment);

        Assert.Equal(ReservationStatus.Confirmed, (await reservations.Reservations.SingleAsync()).Status);
        Assert.Equal(TripSeatStatus.Confirmed, (await reservations.TripSeats.SingleAsync()).Status);
        Assert.Equal("Issued", (await reservations.ReservationSeats.Include(item => item.Ticket)
            .SingleAsync()).Ticket!.Status.ToString());
        Assert.Single(await sales.Sales.ToListAsync());
        Assert.Single(await sales.OutboxMessages.Where(item => item.EventType == "OnlineSaleConfirmed").ToListAsync());
    }

    [Fact]
    public async Task ApprovalConfirmsReservationAndCreatesSaleAndOutboxAtomically()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16").Build();
        await postgres.StartAsync();
        var connectionString = postgres.GetConnectionString();
        await using var sales = CreateSalesContext(connectionString);
        await using var reservations = CreateReservationsContext(connectionString);
        await sales.Database.MigrateAsync();
        await reservations.Database.MigrateAsync();
        var fixture = await SeedAsync(sales, reservations, connectionString);
        var transaction = new OnlinePaymentTransactionCoordinator(sales, reservations);
        var api = new FakeOnlinePaymentsApi(reservations, fixture.Summary);
        var coordinator = new OnlinePaymentApprovalCoordinator(sales, api, transaction, TimeProvider.System);

        await coordinator.CompleteApprovedPaymentAsync(fixture.Payment);

        Assert.Equal(1, await sales.Sales.CountAsync());
        Assert.Equal(1, await sales.OutboxMessages.CountAsync(message => message.EventType == "OnlineSaleConfirmed"));
        var sale = await sales.Sales.Include(item => item.Payment).SingleAsync();
        Assert.Equal(sale.Id, fixture.Payment.SaleId);
        Assert.Equal(fixture.Payment.Id, sale.Payment.Id);
        Assert.Equal(ReservationStatus.Confirmed,
            (await reservations.Reservations.Include(item => item.Seats).SingleAsync()).Status);
        Assert.Equal(TripSeatStatus.Confirmed, (await reservations.TripSeats.SingleAsync()).Status);
        var ticket = await reservations.ReservationSeats.Include(item => item.Ticket).SingleAsync();
        Assert.Equal("Issued", ticket.Ticket!.Status.ToString());

        // Replaying the same approved payment is idempotent.
        await coordinator.CompleteApprovedPaymentAsync(fixture.Payment);
        Assert.Equal(1, await sales.Sales.CountAsync());
        Assert.Equal(1, await sales.OutboxMessages.CountAsync(message => message.EventType == "OnlineSaleConfirmed"));
    }

    [Fact]
    public async Task ReservationConflictRollsBackAllDatabaseChanges()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16").Build();
        await postgres.StartAsync();
        var connectionString = postgres.GetConnectionString();
        await using var sales = CreateSalesContext(connectionString);
        await using var reservations = CreateReservationsContext(connectionString);
        await sales.Database.MigrateAsync();
        await reservations.Database.MigrateAsync();
        var fixture = await SeedAsync(sales, reservations, connectionString);
        var transaction = new OnlinePaymentTransactionCoordinator(sales, reservations);
        var api = new FakeOnlinePaymentsApi(reservations, fixture.Summary) { FailAfterWrite = true };
        var coordinator = new OnlinePaymentApprovalCoordinator(sales, api, transaction, TimeProvider.System);

        await Assert.ThrowsAsync<OnlinePaymentConflictException>(() => coordinator.CompleteApprovedPaymentAsync(fixture.Payment));

        Assert.Empty(await sales.Sales.AsNoTracking().ToListAsync());
        Assert.Empty(await sales.OutboxMessages.AsNoTracking().ToListAsync());
        Assert.Equal(ReservationStatus.Held,
            (await reservations.Reservations.AsNoTracking().SingleAsync()).Status);
        Assert.Equal(TripSeatStatus.Held, (await reservations.TripSeats.AsNoTracking().SingleAsync()).Status);
        Assert.Null((await reservations.ReservationSeats.AsNoTracking().Include(item => item.Ticket).SingleAsync()).Ticket);
    }

    private static async Task<(Payment Payment, OnlineReservationPaymentSummary Summary)> SeedAsync(
        SalesPaymentsDbContext sales, ReservationsDbContext reservations, string connectionString)
    {
        var now = DateTimeOffset.UtcNow;
        var companyId = Guid.NewGuid();
        var agencyId = Guid.NewGuid();
        var tripId = Guid.NewGuid();
        var passengerId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var tripSeat = new TripSeat(Guid.NewGuid(), companyId, agencyId, tripId, 1, TripSeatStatus.Held, 1, 1);
        var reservation = Reservation.CreateDigitalHold(reservationId, companyId, agencyId, tripId, passengerId,
            "token-hash", [tripSeat.Id], now);
        reservation.UpdateContactDetails("912345678", "passenger@example.test", false, now);
        reservation.Seats.Single().UpdatePassengerDuringHold(new PassengerDetails("12345678", "Test", "Passenger", "912345678"));
        reservations.TripSeats.Add(tripSeat);
        reservations.Reservations.Add(reservation);

        var payment = Payment.CreateOnlineAttempt(reservationId, passengerId, Guid.NewGuid(), 50m, now);
        payment.Approve("ord_online_approval", "pay_online_approval", now);
        sales.Payments.Add(payment);
        await reservations.SaveChangesAsync();
        await sales.SaveChangesAsync();
        return (payment, new OnlineReservationPaymentSummary(reservationId, passengerId, companyId, agencyId,
            tripId, "Held", now.AddMinutes(10), 1, 50m, "passenger@example.test", true, true, now.AddHours(1)));
    }

    private static SalesPaymentsDbContext CreateSalesContext(string connectionString) =>
        new(new DbContextOptionsBuilder<SalesPaymentsDbContext>()
            .UseNpgsql(connectionString, options => options.MigrationsHistoryTable("__EFMigrationsHistory", "sales_payments"))
            .Options);

    private static ReservationsDbContext CreateReservationsContext(string connectionString) =>
        new(new DbContextOptionsBuilder<ReservationsDbContext>()
            .UseNpgsql(connectionString, options => options.MigrationsHistoryTable("__EFMigrationsHistory", "reservations"))
            .Options);

    private sealed class FakeOnlinePaymentsApi(ReservationsDbContext db, OnlineReservationPaymentSummary summary)
        : IReservationsOnlinePaymentsApi
    {
        public bool FailAfterWrite { get; init; }

        public Task<OnlineReservationPaymentSummary?> GetOwnedPaymentReservationAsync(Guid reservationId,
            Guid passengerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult<OnlineReservationPaymentSummary?>(reservationId == summary.ReservationId &&
                passengerUserId == summary.PassengerUserId ? summary : null);

        public Task<IReadOnlyList<OnlinePassengerReservationSummary>> GetPassengerReservationsAsync(Guid passengerUserId,
            CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<OnlinePassengerReservationSummary>>([]);

        public Task<OnlinePassengerTicketPdfDetails?> GetOwnedPassengerTicketPdfDetailsAsync(Guid passengerUserId,
            string ticketCode, CancellationToken cancellationToken = default) => Task.FromResult<OnlinePassengerTicketPdfDetails?>(null);

        public Task<OnlineReservationTicketsDetails?> GetOwnedReservationTicketsAsync(Guid passengerUserId, Guid reservationId,
            CancellationToken cancellationToken = default) => Task.FromResult<OnlineReservationTicketsDetails?>(null);

        public async Task<ConfirmedOnlineReservation> ConfirmOwnedReservationAsync(ConfirmOnlineReservationRequest request,
            CancellationToken cancellationToken = default)
        {
            var reservation = await db.Reservations.Include(item => item.Seats).ThenInclude(item => item.Ticket)
                .SingleAsync(item => item.Id == request.ReservationId, cancellationToken);
            var seat = await db.TripSeats.SingleAsync(item => item.Id == reservation.Seats.Single().TripSeatId, cancellationToken);
            if (reservation.Status == ReservationStatus.Expired)
            {
                reservation.ConfirmAfterLatePayment();
                seat.Confirm();
            }
            else
            {
                reservation.Confirm();
                seat.ConfirmHeld();
            }
            var ticket = reservation.Seats.Single().IssueTicket("RA-T000001", request.ConfirmedAtUtc);
            await db.SaveChangesAsync(cancellationToken);
            if (FailAfterWrite) throw new TransportPlatform.Modules.Reservations.Application.Contracts.ReservationConflictException("Simulated conflict after MI04 writes.");
            return new ConfirmedOnlineReservation(reservation.Id, [reservation.Seats.Single().Id], [ticket.Code]);
        }

        public Task<bool> ReleaseOwnedReservationAsync(ReleaseOnlineReservationRequest request,
            CancellationToken cancellationToken = default) => Task.FromResult(false);
    }
}
