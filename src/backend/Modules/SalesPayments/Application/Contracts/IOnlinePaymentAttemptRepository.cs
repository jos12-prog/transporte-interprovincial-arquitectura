using TransportPlatform.Modules.SalesPayments.Domain.Entities;

namespace TransportPlatform.Modules.SalesPayments.Application.Contracts;

/// <summary>
/// Atomic storage port for online payment attempts. Implementations must make client-request
/// idempotency, one pending attempt per reservation, and provider order/payment uniqueness database guarantees.
/// </summary>
public interface IOnlinePaymentAttemptRepository
{
    Task<Payment?> FindByIdAsync(Guid paymentId, CancellationToken cancellationToken = default);
    Task<Payment?> FindByProviderOrderIdAsync(string orderId, CancellationToken cancellationToken = default);
    Task<Payment?> FindByProviderPaymentIdAsync(string paymentId, CancellationToken cancellationToken = default);

    Task<Payment?> FindByRequestAsync(Guid passengerUserId, Guid reservationId, Guid clientRequestId,
        CancellationToken cancellationToken = default);

    Task<Payment?> FindPendingForReservationAsync(Guid reservationId, CancellationToken cancellationToken = default);

    /// <summary>Returns false if another request already owns the reservation's pending attempt or key.</summary>
    Task<bool> TryCreatePendingAsync(Payment payment, CancellationToken cancellationToken = default);

    Task UpdateAsync(Payment payment, CancellationToken cancellationToken = default);
}
