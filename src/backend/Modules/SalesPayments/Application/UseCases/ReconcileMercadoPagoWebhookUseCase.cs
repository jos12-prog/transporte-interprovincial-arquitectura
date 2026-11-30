using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Domain.Enums;

namespace TransportPlatform.Modules.SalesPayments.Application.UseCases;

/// <summary>Resolves a signed Mercado Pago payment notification against the persisted order and queries that order.</summary>
public sealed class ReconcileMercadoPagoWebhookUseCase(
    IOnlinePaymentAttemptRepository attempts,
    ReconcileOnlinePaymentUseCase reconcile)
{
    public async Task<OnlinePaymentResult> ExecuteAsync(string? providerPaymentId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(providerPaymentId) || providerPaymentId.Length > 120)
            return new OnlinePaymentResult(Guid.Empty, PaymentStatus.Pending.ToString(), "Notificación pendiente de verificación.");
        var payment = await attempts.FindByProviderPaymentIdAsync(providerPaymentId.Trim(), cancellationToken);
        if (payment?.ReservationId is null || payment.PassengerUserId is null || payment.ClientRequestId is null)
            return new OnlinePaymentResult(Guid.Empty, PaymentStatus.Pending.ToString(), "Notificación pendiente de verificación.");
        return await reconcile.ExecuteAsync(payment.ReservationId.Value, payment.PassengerUserId.Value,
            payment.ClientRequestId.Value, cancellationToken);
    }
}
