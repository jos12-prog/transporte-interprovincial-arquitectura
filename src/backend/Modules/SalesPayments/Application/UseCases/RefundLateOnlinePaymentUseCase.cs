using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Domain.Enums;
using TransportPlatform.Shared.Contracts.Modules;

namespace TransportPlatform.Modules.SalesPayments.Application.UseCases;

public sealed class RefundLateOnlinePaymentUseCase(
    IReservationsOnlinePaymentsApi reservations,
    IOnlinePaymentAttemptRepository attempts,
    IPaymentGateway gateway,
    TimeProvider timeProvider)
{
    public async Task ExecuteAsync(Guid paymentId, Guid passengerUserId, CancellationToken cancellationToken = default)
    {
        if (paymentId == Guid.Empty || passengerUserId == Guid.Empty)
            throw new OnlinePaymentValidationException("Pago y pasajero son obligatorios.");

        var payment = await attempts.FindByIdAsync(paymentId, cancellationToken)
            ?? throw new OnlinePaymentNotFoundException("No se encontró el pago.");
        if (payment.PassengerUserId != passengerUserId || payment.ReservationId is null)
            throw new OnlinePaymentNotFoundException("No se encontró el pago.");
        var reservation = await reservations.GetOwnedPaymentReservationAsync(payment.ReservationId.Value, passengerUserId, cancellationToken)
            ?? throw new OnlinePaymentNotFoundException("No se encontró la reserva del pasajero.");
        if (reservation.ReservationId != payment.ReservationId.Value || reservation.PassengerUserId != passengerUserId)
            throw new OnlinePaymentNotFoundException("No se encontró la reserva del pasajero.");
        if (!string.Equals(reservation.Status, "Expired", StringComparison.OrdinalIgnoreCase) ||
            payment.Status != PaymentStatus.Approved || string.IsNullOrWhiteSpace(payment.ProviderOrderId))
            throw new OnlinePaymentConflictException("El pago no requiere un reembolso por aprobación tardía.");

        await gateway.RefundAsync(new ProviderRefund(payment.Id, payment.ProviderOrderId,
            payment.Amount, "solicitud_comprador"), cancellationToken);
        payment.Refund(payment.ProviderOrderId, timeProvider.GetUtcNow());
        await attempts.UpdateAsync(payment, cancellationToken);
    }
}
