using Microsoft.EntityFrameworkCore;
using Npgsql;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Domain.Entities;

namespace TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence;

/// <summary>Persists online payment attempts and relies on PostgreSQL unique indexes for concurrency safety.</summary>
public sealed class EfOnlinePaymentAttemptRepository(SalesPaymentsDbContext dbContext)
    : IOnlinePaymentAttemptRepository
{
    public Task<Payment?> FindByIdAsync(Guid paymentId, CancellationToken cancellationToken = default) =>
        dbContext.Payments.SingleOrDefaultAsync(payment => payment.Id == paymentId, cancellationToken);

    public Task<Payment?> FindByProviderOrderIdAsync(string orderId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(orderId)) return Task.FromResult<Payment?>(null);
        var normalized = orderId.Trim();
        return dbContext.Payments.SingleOrDefaultAsync(payment => payment.ProviderOrderId == normalized, cancellationToken);
    }

    public Task<Payment?> FindByProviderPaymentIdAsync(string paymentId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(paymentId)) return Task.FromResult<Payment?>(null);
        var normalized = paymentId.Trim();
        return dbContext.Payments.SingleOrDefaultAsync(payment => payment.ProviderPaymentId == normalized, cancellationToken);
    }

    public Task<Payment?> FindByRequestAsync(Guid passengerUserId, Guid reservationId, Guid clientRequestId,
        CancellationToken cancellationToken = default) =>
        dbContext.Payments.SingleOrDefaultAsync(payment =>
            payment.PassengerUserId == passengerUserId &&
            payment.ReservationId == reservationId &&
            payment.ClientRequestId == clientRequestId,
            cancellationToken);

    public Task<Payment?> FindPendingForReservationAsync(Guid reservationId,
        CancellationToken cancellationToken = default) =>
        dbContext.Payments.SingleOrDefaultAsync(payment =>
            payment.ReservationId == reservationId && payment.Status == Domain.Enums.PaymentStatus.Pending,
            cancellationToken);

    public async Task<bool> TryCreatePendingAsync(Payment payment, CancellationToken cancellationToken = default)
    {
        dbContext.Payments.Add(payment);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (IsUniqueConstraintViolation(exception))
        {
            dbContext.Entry(payment).State = EntityState.Detached;
            return false;
        }
    }

    public async Task UpdateAsync(Payment payment, CancellationToken cancellationToken = default)
    {
        dbContext.Payments.Update(payment);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException exception) =>
        exception.GetBaseException() is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
