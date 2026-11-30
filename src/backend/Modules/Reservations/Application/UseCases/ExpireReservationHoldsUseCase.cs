using TransportPlatform.Modules.Reservations.Application.Contracts;
using TransportPlatform.Shared.Contracts.Modules;

namespace TransportPlatform.Modules.Reservations.Application.UseCases;

public sealed class ExpireReservationHoldsUseCase(
    IReservationRepository repository,
    IOnlinePaymentReservationStatusApi paymentStatusApi,
    TimeProvider timeProvider)
{
    public async Task<int> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var expiredIds = await repository.GetExpiredHoldReservationIdsAsync(now, cancellationToken);
        if (expiredIds.Count == 0) return 0;
        var pendingIds = await paymentStatusApi.GetPendingReservationIdsAsync(expiredIds, cancellationToken);
        return await repository.ExpireHoldsAsync(now, pendingIds, cancellationToken);
    }
}
