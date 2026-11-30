using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Domain.Entities;
using TransportPlatform.Modules.SalesPayments.Domain.Enums;
using TransportPlatform.Shared.Contracts.Modules;

namespace TransportPlatform.Modules.SalesPayments.Application.UseCases;

public sealed class ReconcileOnlinePaymentUseCase(
    IReservationsOnlinePaymentsApi reservations,
    IOnlinePaymentAttemptRepository attempts,
    IPaymentGateway gateway,
    IOnlinePaymentApprovalCoordinator approvalCoordinator,
    TimeProvider timeProvider)
{
    public async Task<OnlinePaymentResult> ExecuteAsync(Guid reservationId, Guid passengerUserId, Guid clientRequestId,
        CancellationToken cancellationToken = default)
    {
        if (reservationId == Guid.Empty || passengerUserId == Guid.Empty || clientRequestId == Guid.Empty)
            throw new OnlinePaymentValidationException("Reserva, pasajero y clientRequestId son obligatorios.");

        var ownedReservation = await reservations.GetOwnedPaymentReservationAsync(reservationId, passengerUserId, cancellationToken)
            ?? throw new OnlinePaymentNotFoundException("No se encontró la reserva del pasajero.");
        if (ownedReservation.ReservationId != reservationId || ownedReservation.PassengerUserId != passengerUserId)
            throw new OnlinePaymentNotFoundException("No se encontró la reserva del pasajero.");
        var payment = await attempts.FindByRequestAsync(passengerUserId, reservationId, clientRequestId, cancellationToken)
            ?? throw new OnlinePaymentNotFoundException("No se encontró el intento de pago.");

        if (payment.Status == PaymentStatus.Approved)
        {
            await CompleteOrRefundLateApprovalAsync(payment, cancellationToken);
            return new OnlinePaymentResult(payment.Id, payment.Status.ToString(), payment.UserMessage);
        }
        if (payment.Status != PaymentStatus.Pending)
            return new OnlinePaymentResult(payment.Id, payment.Status.ToString(), payment.UserMessage);

        var providerResult = !string.IsNullOrWhiteSpace(payment.ProviderOrderId)
            ? await gateway.GetOrderAsync(payment.ProviderOrderId, cancellationToken)
            : payment.CreatedAtUtc is { } createdAt
                ? await gateway.SearchOrderAsync(payment.Id, createdAt, cancellationToken)
                : null;
        if (providerResult is null) return new OnlinePaymentResult(payment.Id, PaymentStatus.Pending.ToString(), "El pago sigue en verificación.");
        if (!string.IsNullOrWhiteSpace(providerResult.OrderId))
            payment.RecordPendingProviderIds(providerResult.OrderId, providerResult.PaymentId);
        var providerOrderId = payment.ProviderOrderId ?? providerResult.OrderId;

        switch (providerResult.Outcome)
        {
            case PaymentProviderOutcome.Approved when !string.IsNullOrWhiteSpace(providerOrderId) &&
                !string.IsNullOrWhiteSpace(providerResult.PaymentId):
                payment.Approve(providerOrderId, providerResult.PaymentId, timeProvider.GetUtcNow());
                await attempts.UpdateAsync(payment, cancellationToken);
                await CompleteOrRefundLateApprovalAsync(payment, cancellationToken);
                break;
            case PaymentProviderOutcome.Rejected:
                payment.Reject(providerResult.OrderId, providerResult.PaymentId, string.IsNullOrWhiteSpace(providerResult.UserMessage)
                    ? "La tarjeta fue rechazada." : providerResult.UserMessage.Trim());
                await attempts.UpdateAsync(payment, cancellationToken);
                break;
            case PaymentProviderOutcome.Error:
            case PaymentProviderOutcome.RequiresThreeDs:
                payment.MarkError(providerResult.OrderId, providerResult.PaymentId, providerResult.Outcome == PaymentProviderOutcome.RequiresThreeDs
                    ? "La autenticación 3DS no está disponible para esta compra."
                    : string.IsNullOrWhiteSpace(providerResult.UserMessage) ? "No se pudo completar el pago." : providerResult.UserMessage.Trim());
                await attempts.UpdateAsync(payment, cancellationToken);
                break;
            default:
                return new OnlinePaymentResult(payment.Id, PaymentStatus.Pending.ToString(), "El pago sigue en verificación.");
        }

        return new OnlinePaymentResult(payment.Id, payment.Status.ToString(), payment.UserMessage);
    }

    private async Task CompleteOrRefundLateApprovalAsync(Payment payment, CancellationToken cancellationToken)
    {
        try
        {
            await approvalCoordinator.CompleteApprovedPaymentAsync(payment, cancellationToken);
        }
        catch (OnlinePaymentConflictException)
        {
            if (string.IsNullOrWhiteSpace(payment.ProviderOrderId)) throw;
            await gateway.RefundAsync(new ProviderRefund(payment.Id, payment.ProviderOrderId,
                payment.Amount, "solicitud_comprador"), cancellationToken);
            payment.Refund(payment.ProviderOrderId, timeProvider.GetUtcNow());
            await attempts.UpdateAsync(payment, cancellationToken);
            throw new OnlinePaymentConflictException("La reserva ya no está disponible; el pago fue devuelto.");
        }
    }
}
