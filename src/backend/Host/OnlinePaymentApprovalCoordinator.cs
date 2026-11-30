using System.Data.Common;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using TransportPlatform.Modules.Reservations.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Domain.Entities;
using TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence;
using TransportPlatform.Shared.Contracts.Modules;
using TransportPlatform.Shared.Contracts.Reservations;

namespace TransportPlatform.Host;

/// <summary>Coordinates the approved digital payment with MI04 confirmation in one Host transaction.</summary>
public sealed class OnlinePaymentApprovalCoordinator(
    SalesPaymentsDbContext sales,
    IReservationsOnlinePaymentsApi reservationsApi,
    IOnlinePaymentTransactionCoordinator transactions,
    TimeProvider timeProvider) : IOnlinePaymentApprovalCoordinator
{
    public async Task CompleteApprovedPaymentAsync(Payment payment, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payment);
        if (payment.Status != TransportPlatform.Modules.SalesPayments.Domain.Enums.PaymentStatus.Approved ||
            payment.ReservationId is null || payment.PassengerUserId is null || payment.ClientRequestId is null ||
            string.IsNullOrWhiteSpace(payment.ProviderOrderId) || string.IsNullOrWhiteSpace(payment.ProviderPaymentId))
            throw new OnlinePaymentConflictException("El pago aprobado no tiene los datos necesarios para emitir la venta.");

        try
        {
            await transactions.ExecuteAsync(async ct =>
            {
                var existing = await sales.Sales.AsNoTracking().AnyAsync(item =>
                    item.ReservationId == payment.ReservationId && item.ClientRequestId == payment.ClientRequestId,
                    ct);
                if (existing) return true;

                var reservation = await reservationsApi.GetOwnedPaymentReservationAsync(
                    payment.ReservationId.Value, payment.PassengerUserId.Value, ct);
                if (reservation is null || reservation.PassengerUserId != payment.PassengerUserId ||
                    !reservation.TripIsScheduled || reservation.DepartureAtUtc <= timeProvider.GetUtcNow() ||
                    reservation.SeatCount is < 1 or > Sale.MaximumSeats ||
                    reservation.TotalAmount != payment.Amount || !reservation.PassengerDetailsComplete)
                    throw new OnlinePaymentConflictException("La reserva del pago no está disponible para emitir pasajes.");

                ConfirmedOnlineReservation confirmed;
                try
                {
                    confirmed = await reservationsApi.ConfirmOwnedReservationAsync(new ConfirmOnlineReservationRequest(
                        reservation.ReservationId, payment.PassengerUserId.Value,
                        payment.ApprovedAtUtc ?? timeProvider.GetUtcNow()), ct);
                }
                catch (ReservationConflictException exception)
                {
                    throw new OnlinePaymentConflictException(exception.Message);
                }
                catch (ReservationNotFoundException exception)
                {
                    throw new OnlinePaymentConflictException(exception.Message);
                }

                var saleSequence = await NextSaleSequenceAsync(ct);
                var saleId = Guid.NewGuid();
                var unitPrice = payment.Amount / reservation.SeatCount;
                var sale = Sale.CreateDigital(saleId, $"RA-V{saleSequence:D6}", reservation.CompanyId,
                    reservation.AgencyId, reservation.TripId, payment.PassengerUserId.Value,
                    reservation.ReservationId, payment.ClientRequestId.Value, unitPrice, reservation.SeatCount,
                    payment, timeProvider.GetUtcNow());
                sales.Sales.Add(sale);
                var payload = JsonSerializer.Serialize(new
                {
                    saleId = sale.Id,
                    saleCode = sale.Code,
                    paymentId = payment.Id,
                    providerOrderId = payment.ProviderOrderId,
                    providerPaymentId = payment.ProviderPaymentId,
                    reservationId = reservation.ReservationId,
                    companyId = reservation.CompanyId,
                    agencyId = reservation.AgencyId,
                    tripId = reservation.TripId,
                    ticketCodes = confirmed.TicketCodes,
                    notification = confirmed.Notification is { } notification
                        ? new
                        {
                            notification.WhatsappConsent,
                            notification.WhatsappConsentAtUtc,
                            notification.PassengerFirstName,
                            notification.ContactPhone,
                            notification.Origin,
                            notification.Destination,
                            notification.DepartureAtUtc,
                            notification.SeatNumbers
                        }
                        : null
                });
                sales.OutboxMessages.Add(new OutboxMessage(Guid.NewGuid(), "OnlineSaleConfirmed", payload,
                    timeProvider.GetUtcNow()));
                return true;
            }, cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            // A concurrent confirmation may have committed the same sale first.
            var alreadyCreated = await sales.Sales.AsNoTracking().AnyAsync(item =>
                item.ReservationId == payment.ReservationId && item.ClientRequestId == payment.ClientRequestId,
                cancellationToken);
            if (!alreadyCreated)
                throw new OnlinePaymentConflictException("El pago ya fue procesado o entra en conflicto con otra venta.");
        }
    }

    private async Task<long> NextSaleSequenceAsync(CancellationToken cancellationToken)
    {
        await using var command = sales.Database.GetDbConnection().CreateCommand();
        if (sales.Database.CurrentTransaction is { } transaction)
            command.Transaction = transaction.GetDbTransaction();
        command.CommandText = "SELECT nextval('sales_payments.sale_code_seq')";
        var value = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.GetBaseException() is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
