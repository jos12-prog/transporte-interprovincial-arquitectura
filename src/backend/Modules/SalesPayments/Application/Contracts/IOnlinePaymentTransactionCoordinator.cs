namespace TransportPlatform.Modules.SalesPayments.Application.Contracts;

/// <summary>Runs MI04/MI05 work in one database transaction coordinated by the Host.</summary>
public interface IOnlinePaymentTransactionCoordinator
{
    Task<TResult> ExecuteAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken = default);
}
