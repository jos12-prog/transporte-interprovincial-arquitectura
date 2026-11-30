using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using TransportPlatform.Modules.Reservations.Application.Contracts;
using TransportPlatform.Modules.Reservations.Application.UseCases;
using TransportPlatform.Modules.Reservations.Domain.Entities;
using TransportPlatform.Modules.Reservations.Domain.Enums;
using TransportPlatform.Modules.Reservations.Infrastructure;
using TransportPlatform.Modules.Reservations.Infrastructure.Persistence;
using TransportPlatform.Modules.SalesPayments.Domain.Entities;
using TransportPlatform.Modules.SalesPayments.Domain.Enums;
using TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence;
using TransportPlatform.Shared.Contracts.Modules;
using Xunit;

namespace TransportPlatform.Integration.Tests;

public sealed class OnlinePaymentHoldExpirationTests
{
    [Fact]
    public async Task ExpiredHoldIsSkippedForPendingPaymentAndReleasedAfterPaymentError()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16").Build();
        await postgres.StartAsync();
        var connectionString = postgres.GetConnectionString();
        var now = new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["POSTGRES_CONNECTION_STRING"] = connectionString
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddReservationsInfrastructure(configuration);
        services.AddSingleton<TimeProvider>(new FrozenTimeProvider(now));
        services.AddDbContext<SalesPaymentsDbContext>(options => options.UseNpgsql(connectionString,
            provider => provider.MigrationsHistoryTable("__EFMigrationsHistory", "sales_payments")));
        services.AddScoped<IOnlinePaymentReservationStatusApi, SalesPaymentsOnlinePaymentReservationStatusApi>();
        await using var serviceProvider = services.BuildServiceProvider();

        var reservationId = Guid.NewGuid();
        var passengerId = Guid.NewGuid();
        var tripId = Guid.NewGuid();
        var tripSeatId = Guid.NewGuid();
        var payment = Payment.CreateOnlineAttempt(reservationId, passengerId, Guid.NewGuid(), 25m,
            now.AddMinutes(-11));

        await using (var scope = serviceProvider.CreateAsyncScope())
        {
            var reservations = scope.ServiceProvider.GetRequiredService<ReservationsDbContext>();
            var sales = scope.ServiceProvider.GetRequiredService<SalesPaymentsDbContext>();
            await reservations.Database.MigrateAsync();
            await sales.Database.MigrateAsync();
            var reservation = Reservation.CreateDigitalHold(reservationId, Guid.NewGuid(), Guid.NewGuid(), tripId,
                passengerId, "hold-token-hash", [tripSeatId], now.AddMinutes(-11));
            var seat = new TripSeat(tripSeatId, reservation.CompanyId, reservation.AgencyId, tripId, 1,
                TripSeatStatus.Held, 1, 1);
            reservations.Reservations.Add(reservation);
            reservations.TripSeats.Add(seat);
            sales.Payments.Add(payment);
            await reservations.SaveChangesAsync();
            await sales.SaveChangesAsync();

            var useCase = scope.ServiceProvider.GetRequiredService<ExpireReservationHoldsUseCase>();
            Assert.Equal(0, await useCase.ExecuteAsync());
            Assert.Equal(ReservationStatus.Held, (await reservations.Reservations.SingleAsync()).Status);

            payment.MarkError("ord_rejected", "pay_rejected", "La tarjeta fue rechazada.");
            await sales.SaveChangesAsync();
            Assert.Equal(1, await useCase.ExecuteAsync());
            Assert.Equal(ReservationStatus.Expired, (await reservations.Reservations.SingleAsync()).Status);
            Assert.Equal(TripSeatStatus.Available, (await reservations.TripSeats.SingleAsync()).Status);
        }
    }

    private sealed class FrozenTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
