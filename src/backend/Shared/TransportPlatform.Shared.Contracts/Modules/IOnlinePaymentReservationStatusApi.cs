namespace TransportPlatform.Shared.Contracts.Modules;

/// <summary>Exposes only the online-payment state needed by MI04 hold expiration.</summary>
public interface IOnlinePaymentReservationStatusApi
{
    Task<IReadOnlySet<Guid>> GetPendingReservationIdsAsync(
        IReadOnlyCollection<Guid> reservationIds,
        CancellationToken cancellationToken = default);
}
