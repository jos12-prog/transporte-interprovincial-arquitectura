using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using TransportPlatform.Modules.SalesPayments.Domain.Entities;
using TransportPlatform.Modules.SalesPayments.Domain.Enums;
using TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence;
using Xunit;

namespace TransportPlatform.Integration.Tests;

public sealed class OnlinePaymentAttemptRepositoryTests
{
    [Fact]
    public async Task PendingAttemptWithoutKnownChargeSurvivesContextRestartAndBlocksAnotherCharge()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16").Build();
        await postgres.StartAsync();
        var connectionString = postgres.GetConnectionString();
        var passengerId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var firstRequestId = Guid.NewGuid();
        var payment = Payment.CreateOnlineAttempt(reservationId, passengerId, firstRequestId, 25m,
            DateTimeOffset.UtcNow);

        await using (var writeContext = CreateContext(connectionString))
        {
            await writeContext.Database.MigrateAsync();
            var repository = new EfOnlinePaymentAttemptRepository(writeContext);
            Assert.True(await repository.TryCreatePendingAsync(payment));
        }

        await using (var recoveryContext = CreateContext(connectionString))
        {
            var repository = new EfOnlinePaymentAttemptRepository(recoveryContext);
            var recovered = await repository.FindPendingForReservationAsync(reservationId);

            Assert.NotNull(recovered);
            Assert.Equal(PaymentStatus.Pending, recovered.Status);
            Assert.Null(recovered.ProviderOrderId);
            Assert.Null(recovered.ProviderPaymentId);

            var secondRequest = Payment.CreateOnlineAttempt(reservationId, passengerId, Guid.NewGuid(), 25m,
                DateTimeOffset.UtcNow);
            Assert.False(await repository.TryCreatePendingAsync(secondRequest));
            Assert.Equal(firstRequestId,
                (await repository.FindByRequestAsync(passengerId, reservationId, firstRequestId))!.ClientRequestId);
        }
    }

    [Fact]
    public async Task DuplicateProviderOrderAndPaymentIdsAreRejectedByDatabaseUniqueIndexes()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16").Build();
        await postgres.StartAsync();
        var connectionString = postgres.GetConnectionString();
        var firstId = await CreatePendingAsync(connectionString, Guid.NewGuid(), Guid.NewGuid());
        var secondId = await CreatePendingAsync(connectionString, Guid.NewGuid(), Guid.NewGuid());

        await using (var firstContext = CreateContext(connectionString))
        {
            var repository = new EfOnlinePaymentAttemptRepository(firstContext);
            var first = await repository.FindByIdAsync(firstId);
            first!.RecordPendingProviderIds("ord_same_provider", "pay_same_provider");
            await repository.UpdateAsync(first);
        }

        await using (var secondContext = CreateContext(connectionString))
        {
            var repository = new EfOnlinePaymentAttemptRepository(secondContext);
            var second = await repository.FindByIdAsync(secondId);
            second!.RecordPendingProviderIds("ord_same_provider", "pay_other");

            await Assert.ThrowsAsync<DbUpdateException>(() => repository.UpdateAsync(second));
        }

        var thirdId = await CreatePendingAsync(connectionString, Guid.NewGuid(), Guid.NewGuid());
        await using var thirdContext = CreateContext(connectionString);
        var third = await new EfOnlinePaymentAttemptRepository(thirdContext).FindByIdAsync(thirdId);
        third!.RecordPendingProviderIds("ord_other", "pay_same_provider");
        await Assert.ThrowsAsync<DbUpdateException>(() => new EfOnlinePaymentAttemptRepository(thirdContext).UpdateAsync(third));
    }

    [Fact]
    public async Task ConcurrentPaymentRequestsForOneReservationLeaveOnlyOnePendingAttempt()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16").Build();
        await postgres.StartAsync();
        var connectionString = postgres.GetConnectionString();
        var reservationId = Guid.NewGuid();
        var passengerId = Guid.NewGuid();
        await using (var migrator = CreateContext(connectionString))
        {
            await migrator.Database.MigrateAsync();
        }

        var barrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<bool> CreateAsync(Guid requestId)
        {
            await using var context = CreateContext(connectionString);
            await barrier.Task;
            return await new EfOnlinePaymentAttemptRepository(context).TryCreatePendingAsync(
                Payment.CreateOnlineAttempt(reservationId, passengerId, requestId, 25m, DateTimeOffset.UtcNow));
        }

        var attempts = new[] { CreateAsync(Guid.NewGuid()), CreateAsync(Guid.NewGuid()) };
        barrier.SetResult();
        var results = await Task.WhenAll(attempts);

        Assert.Single(results, created => created);
        await using var verify = CreateContext(connectionString);
        Assert.Equal(1, await verify.Payments.CountAsync(payment => payment.ReservationId == reservationId &&
            payment.Status == PaymentStatus.Pending));
    }

    private static async Task<Guid> CreatePendingAsync(string connectionString, Guid reservationId,
        Guid passengerId)
    {
        await using var context = CreateContext(connectionString);
        await context.Database.MigrateAsync();
        var payment = Payment.CreateOnlineAttempt(reservationId, passengerId, Guid.NewGuid(), 25m,
            DateTimeOffset.UtcNow);
        Assert.True(await new EfOnlinePaymentAttemptRepository(context).TryCreatePendingAsync(payment));
        return payment.Id;
    }

    private static SalesPaymentsDbContext CreateContext(string connectionString) =>
        new(new DbContextOptionsBuilder<SalesPaymentsDbContext>()
            .UseNpgsql(connectionString, options => options.MigrationsHistoryTable(
                "__EFMigrationsHistory", "sales_payments"))
            .Options);
}
