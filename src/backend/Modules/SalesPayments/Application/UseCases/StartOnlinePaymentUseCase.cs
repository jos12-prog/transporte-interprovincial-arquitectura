using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Domain.Entities;
using TransportPlatform.Modules.SalesPayments.Domain.Enums;
using TransportPlatform.Shared.Contracts.Modules;
using TransportPlatform.Shared.Contracts.Reservations;

namespace TransportPlatform.Modules.SalesPayments.Application.UseCases;

public sealed class StartOnlinePaymentUseCase(
    IReservationsOnlinePaymentsApi reservations,
    IOnlinePaymentAttemptRepository attempts,
    IPaymentGateway gateway,
    IOnlinePaymentApprovalCoordinator approvalCoordinator,
    TimeProvider timeProvider)
{
    public async Task<OnlinePaymentResult> ExecuteAsync(Guid reservationId, Guid passengerUserId,
        Guid clientRequestId, string token, CancellationToken cancellationToken = default,
        string paymentMethodId = "visa", int installments = 1, string? identificationType = null, string? identificationNumber = null)
    {
        if (reservationId == Guid.Empty || passengerUserId == Guid.Empty || clientRequestId == Guid.Empty || string.IsNullOrWhiteSpace(token))
            throw new OnlinePaymentValidationException("Reserva, pasajero, clientRequestId y token de pago son obligatorios.");

        var existing = await attempts.FindByRequestAsync(passengerUserId, reservationId, clientRequestId, cancellationToken);
        if (existing is not null) return await ResumeExistingAsync(existing, cancellationToken);

        var reservation = await GetEligibleReservationAsync(reservationId, passengerUserId, cancellationToken);
        if (!reservation.TripIsScheduled || reservation.DepartureAtUtc <= timeProvider.GetUtcNow())
            throw new OnlinePaymentConflictException("El viaje ya partió o no está disponible.");
        if (!reservation.TripIsScheduled || !string.Equals(reservation.Status, "Held", StringComparison.OrdinalIgnoreCase) ||
            reservation.ExpiresAtUtc <= timeProvider.GetUtcNow().AddSeconds(30))
            throw new OnlinePaymentConflictException("La reserva venció o quedan menos de 30 segundos para pagar.");
        if (!reservation.PassengerDetailsComplete || string.IsNullOrWhiteSpace(reservation.ContactEmail) ||
            reservation.TotalAmount <= 0 || reservation.SeatCount < 1)
            throw new OnlinePaymentConflictException("Completa los datos del pasajero antes de iniciar el pago.");

        if (await attempts.FindPendingForReservationAsync(reservationId, cancellationToken) is not null)
            throw new OnlinePaymentConflictException("La reserva ya tiene un pago pendiente de resolución.");

        Payment payment;
        try
        {
            payment = Payment.CreateOnlineAttempt(reservationId, passengerUserId, clientRequestId, reservation.TotalAmount,
                timeProvider.GetUtcNow());
        }
        catch (ArgumentException exception)
        {
            throw new OnlinePaymentValidationException(exception.Message);
        }

        if (!await attempts.TryCreatePendingAsync(payment, cancellationToken))
        {
            var idempotent = await attempts.FindByRequestAsync(passengerUserId, reservationId, clientRequestId, cancellationToken);
            if (idempotent is not null) return await ResumeExistingAsync(idempotent, cancellationToken);
            throw new OnlinePaymentConflictException("Otro intento de pago ya está en curso para esta reserva.");
        }

        try
        {
            var providerResult = await gateway.CreateChargeAsync(new CreateChargeCommand(payment.Id, reservationId,
                token.Trim(), payment.Amount, reservation.ContactEmail,
                $"Compra de {reservation.SeatCount} asiento(s) RutaAndina", paymentMethodId, installments,
                identificationType, identificationNumber), cancellationToken);
            return await ApplyProviderResultAsync(payment, providerResult, cancellationToken);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // The order outcome is ambiguous. Keep PENDING so reconciliation can query Mercado Pago.
            return new OnlinePaymentResult(payment.Id, PaymentStatus.Pending.ToString(), "El pago sigue en verificación.");
        }
        catch (HttpRequestException)
        {
            return new OnlinePaymentResult(payment.Id, PaymentStatus.Pending.ToString(), "El pago sigue en verificación.");
        }
    }

    private async Task<OnlinePaymentResult> ResumeExistingAsync(Payment payment, CancellationToken cancellationToken)
    {
        if (payment.Status == PaymentStatus.Approved)
            await approvalCoordinator.CompleteApprovedPaymentAsync(payment, cancellationToken);
        return new OnlinePaymentResult(payment.Id, payment.Status.ToString(), payment.UserMessage);
    }

    private async Task<OnlinePaymentResult> ApplyProviderResultAsync(Payment payment, ProviderCharge result,
        CancellationToken cancellationToken)
    {
        switch (result.Outcome)
        {
            case PaymentProviderOutcome.Approved when !string.IsNullOrWhiteSpace(result.OrderId) && !string.IsNullOrWhiteSpace(result.PaymentId):
                payment.Approve(result.OrderId, result.PaymentId, timeProvider.GetUtcNow());
                await attempts.UpdateAsync(payment, cancellationToken);
                await CompleteOrRefundLateApprovalAsync(payment, cancellationToken);
                break;
            case PaymentProviderOutcome.Rejected:
                payment.Reject(result.OrderId, result.PaymentId, UserMessage(result.UserMessage, "La tarjeta fue rechazada."));
                await attempts.UpdateAsync(payment, cancellationToken);
                break;
            case PaymentProviderOutcome.Error:
            case PaymentProviderOutcome.RequiresThreeDs:
                payment.MarkError(result.OrderId, result.PaymentId, result.Outcome == PaymentProviderOutcome.RequiresThreeDs
                    ? "La autenticación 3DS no está disponible para esta compra."
                    : UserMessage(result.UserMessage, "No se pudo completar el pago."));
                await attempts.UpdateAsync(payment, cancellationToken);
                break;
            case PaymentProviderOutcome.Pending:
                if (!string.IsNullOrWhiteSpace(result.OrderId)) payment.RecordPendingProviderIds(result.OrderId, result.PaymentId);
                await attempts.UpdateAsync(payment, cancellationToken);
                break;
            case PaymentProviderOutcome.Approved:
                // An approval without a stable provider id cannot be committed safely.
                break;
            default:
                throw new OnlinePaymentValidationException("El proveedor devolvió un estado de pago desconocido.");
        }

        return new OnlinePaymentResult(payment.Id, payment.Status.ToString(), payment.UserMessage);
    }

    private async Task<OnlineReservationPaymentSummary> GetEligibleReservationAsync(Guid reservationId, Guid passengerUserId,
        CancellationToken cancellationToken)
    {
        var result = await reservations.GetOwnedPaymentReservationAsync(reservationId, passengerUserId, cancellationToken)
            ?? throw new OnlinePaymentNotFoundException("No se encontró la reserva del pasajero.");
        if (result.ReservationId != reservationId || result.PassengerUserId != passengerUserId)
            throw new OnlinePaymentNotFoundException("No se encontró la reserva del pasajero.");
        return result;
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

    private static string UserMessage(string? message, string fallback) =>
        string.IsNullOrWhiteSpace(message) ? fallback : message.Trim();
}
