using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TransportPlatform.Modules.Reservations.Infrastructure.Persistence;
using TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;

namespace TransportPlatform.Host;

public sealed class OnlinePaymentTransactionCoordinator(
    SalesPaymentsDbContext salesPayments,
    ReservationsDbContext reservations) : IOnlinePaymentTransactionCoordinator
{
    public async Task<TResult> ExecuteAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);

        reservations.Database.SetDbConnection(salesPayments.Database.GetDbConnection());
        await using var transaction = await salesPayments.Database.BeginTransactionAsync(cancellationToken);
        await reservations.Database.UseTransactionAsync(transaction.GetDbTransaction(), cancellationToken);

        try
        {
            var result = await operation(cancellationToken);
            await salesPayments.SaveChangesAsync(cancellationToken);
            await reservations.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
        finally
        {
            await reservations.Database.UseTransactionAsync(null, cancellationToken);
        }
    }
}
