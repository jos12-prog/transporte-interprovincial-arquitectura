using Microsoft.EntityFrameworkCore;
using TransportPlatform.Modules.SalesPayments.Domain.Enums;
using TransportPlatform.Shared.Contracts.Modules;

namespace TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence;

public sealed class SalesPaymentsOnlinePaymentReservationStatusApi(SalesPaymentsDbContext dbContext)
    : IOnlinePaymentReservationStatusApi
{
    public async Task<IReadOnlySet<Guid>> GetPendingReservationIdsAsync(
        IReadOnlyCollection<Guid> reservationIds,
        CancellationToken cancellationToken = default)
    {
        if (reservationIds.Count == 0) return new HashSet<Guid>();
        var ids = reservationIds.Distinct().ToArray();
        var pendingIds = await dbContext.Payments.AsNoTracking()
            .Where(payment => payment.ReservationId.HasValue && ids.Contains(payment.ReservationId.Value) &&
                payment.Status == PaymentStatus.Pending)
            .Select(payment => payment.ReservationId!.Value)
            .Distinct()
            .ToArrayAsync(cancellationToken);
        return pendingIds.ToHashSet();
    }
}
