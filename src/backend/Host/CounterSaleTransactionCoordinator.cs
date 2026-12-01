using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using TransportPlatform.Modules.Reservations.Domain.Enums;
using TransportPlatform.Modules.Reservations.Infrastructure.Persistence;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Domain.Entities;
using TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence;
using TransportPlatform.Modules.TransportScheduling.Domain.Entities;
using TransportPlatform.Modules.TransportScheduling.Infrastructure.Persistence;
using TransportPlatform.Shared.Contracts.Modules;
using TransportPlatform.Shared.Contracts.Reservations;

namespace TransportPlatform.Host;

public sealed class CounterSaleTransactionCoordinator(
    SalesPaymentsDbContext sales,
    ReservationsDbContext reservations,
    TransportSchedulingDbContext scheduling,
    ITripReservationGuard tripReservationGuard,
    TimeProvider timeProvider) : ICounterSaleTransactionCoordinator
{
    public async Task<CounterSaleResult?> FindExistingAsync(Guid agencyId, Guid clientRequestId, CancellationToken cancellationToken = default)
    {
        var sale = await sales.Sales.AsNoTracking().Include(item => item.Payment)
            .SingleOrDefaultAsync(item => item.AgencyId == agencyId && item.ClientRequestId == clientRequestId, cancellationToken);
        return sale is null ? null : await BuildResultAsync(sale, cancellationToken);
    }

    public async Task<CounterSaleResult> CreateAsync(
        Guid companyId,
        Guid agencyId,
        Guid agentUserId,
        CreateCounterSaleRequest request,
        IReservationsCounterSalesApi reservationsApi,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reservationsApi);
        scheduling.Database.SetDbConnection(sales.Database.GetDbConnection());
        reservations.Database.SetDbConnection(sales.Database.GetDbConnection());
        await using var transaction = await sales.Database.BeginTransactionAsync(cancellationToken);
        await scheduling.Database.UseTransactionAsync(transaction.GetDbTransaction(), cancellationToken);
        await reservations.Database.UseTransactionAsync(transaction.GetDbTransaction(), cancellationToken);

        try
        {
            var existing = await sales.Sales.AsNoTracking().Include(item => item.Payment)
                .SingleOrDefaultAsync(item => item.AgencyId == agencyId && item.ClientRequestId == request.ClientRequestId, cancellationToken);
            if (existing is not null)
            {
                await transaction.CommitAsync(cancellationToken);
                await reservations.Database.UseTransactionAsync(null, cancellationToken);
                await scheduling.Database.UseTransactionAsync(null, cancellationToken);
                return await BuildResultAsync(existing, cancellationToken);
            }

            if (!await tripReservationGuard.LockActiveTripAsync(request.TripId, transaction.GetDbTransaction(), cancellationToken))
            {
                throw new CounterSaleConflictException("The trip is cancelled or unavailable.");
            }

            existing = await sales.Sales.AsNoTracking().Include(item => item.Payment)
                .SingleOrDefaultAsync(item => item.AgencyId == agencyId && item.ClientRequestId == request.ClientRequestId, cancellationToken);
            if (existing is not null)
            {
                await transaction.CommitAsync(cancellationToken);
                await reservations.Database.UseTransactionAsync(null, cancellationToken);
                await scheduling.Database.UseTransactionAsync(null, cancellationToken);
                return await BuildResultAsync(existing, cancellationToken);
            }

            var trip = await scheduling.Trips.AsNoTracking().SingleOrDefaultAsync(item => item.Id == request.TripId, cancellationToken);
            if (trip is null)
            {
                throw new CounterSaleNotFoundException("The trip was not found.");
            }

            if (trip.Status != TripStatus.Scheduled || trip.CompanyId != companyId || trip.AgencyId != agencyId ||
                trip.DepartureAtUtc <= timeProvider.GetUtcNow())
            {
                throw new CounterSaleConflictException("The trip cannot be sold for this agency or has already departed.");
            }

            var ids = request.TripSeatIds.Order().ToArray();
            var lockedSeats = await reservations.TripSeats
                .FromSqlInterpolated($"SELECT * FROM reservations.trip_seats WHERE id = ANY ({ids}) ORDER BY id FOR UPDATE")
                .ToListAsync(cancellationToken);
            if (lockedSeats.Count != ids.Length || lockedSeats.Any(seat => seat.TripId != trip.Id || seat.CompanyId != companyId || seat.AgencyId != agencyId))
            {
                throw new CounterSaleNotFoundException("One or more trip seats were not found for this agency.");
            }

            if (lockedSeats.Any(seat => seat.Status != TripSeatStatus.Available))
            {
                var unavailable = lockedSeats.Where(seat => seat.Status != TripSeatStatus.Available)
                    .Select(seat => seat.SeatNumber).Order().ToArray();
                throw new CounterSaleConflictException($"El asiento{(unavailable.Length == 1 ? "" : "s")} {string.Join(", ", unavailable)} ya no está libre.");
            }

            var ticketCodes = new Dictionary<Guid, string>();
            foreach (var seatId in request.TripSeatIds)
            {
                var sequence = await NextValueAsync(transaction.GetDbTransaction(), "reservations.ticket_code_seq", cancellationToken);
                ticketCodes.Add(seatId, $"RA-T{sequence:D6}");
            }

            var reservationId = Guid.NewGuid();
            var reservation = await reservationsApi.ConfirmCounterReservationAsync(new ConfirmCounterReservationRequest(
                reservationId,
                companyId,
                agencyId,
                trip.Id,
                timeProvider.GetUtcNow(),
                request.TripSeatIds.Select((seatId, index) =>
                {
                    var passenger = request.Passengers[index];
                    return new CounterSeatPassenger(seatId, ticketCodes[seatId], passenger.Dni,
                        passenger.FirstNames, passenger.LastNames, passenger.Phone);
                }).ToArray()), cancellationToken);

            var saleSequence = await NextValueAsync(transaction.GetDbTransaction(), "sales_payments.sale_code_seq", cancellationToken);
            var sale = Sale.Create(Guid.NewGuid(), $"RA-V{saleSequence:D6}", companyId, agencyId, trip.Id, agentUserId,
                reservationId, request.ClientRequestId, trip.Price, request.TripSeatIds.Count, request.PaymentMethod,
                timeProvider.GetUtcNow(), request.AmountReceived, request.OperationCode);
            sales.Sales.Add(sale);

            var safePayload = JsonSerializer.Serialize(new
            {
                saleId = sale.Id,
                saleCode = sale.Code,
                companyId,
                agencyId,
                tripId = trip.Id,
                sale.TotalAmount,
                paymentMethod = sale.Payment.Method.ToString(),
                ticketCodes = reservation.TicketCodes
            });
            sales.OutboxMessages.Add(new OutboxMessage(Guid.NewGuid(), "CounterSaleCompleted", safePayload, sale.CreatedAtUtc));

            var whatsappCandidates = request.TripSeatIds.Select((seatId, index) =>
            {
                var passenger = request.Passengers[index];
                var seat = lockedSeats.Single(item => item.Id == seatId);
                return new CounterSaleWhatsappCandidate(seat.SeatNumber, passenger.FirstNames, passenger.Phone);
            });
            sales.OutboxMessages.AddRange(CounterSaleWhatsappNotificationBuilder.Build(
                request.WhatsappConsent,
                sale.Code,
                sale.CreatedAtUtc,
                trip.OriginCitySnapshot,
                trip.DestinationCitySnapshot,
                trip.DepartureAtUtc,
                whatsappCandidates));

            await sales.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            await reservations.Database.UseTransactionAsync(null, cancellationToken);
            await scheduling.Database.UseTransactionAsync(null, cancellationToken);

            return await BuildResultAsync(sale, cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            await transaction.RollbackAsync(cancellationToken);
            await reservations.Database.UseTransactionAsync(null, cancellationToken);
            await scheduling.Database.UseTransactionAsync(null, cancellationToken);
            var retry = await FindExistingAsync(agencyId, request.ClientRequestId, cancellationToken);
            if (retry is not null)
            {
                return retry;
            }

            throw new CounterSaleConflictException("The sale conflicts with a reservation or another request.");
        }
        catch (InvalidOperationException exception) when (exception.Message.Contains("no longer available", StringComparison.OrdinalIgnoreCase))
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new CounterSaleConflictException(exception.Message);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
        finally
        {
            await reservations.Database.UseTransactionAsync(null, cancellationToken);
            await scheduling.Database.UseTransactionAsync(null, cancellationToken);
        }
    }

    private async Task<CounterSaleResult> BuildResultAsync(Sale sale, CancellationToken cancellationToken)
    {
        var reservationSeats = await reservations.ReservationSeats.AsNoTracking()
            .Where(item => item.ReservationId == sale.ReservationId)
            .Include(item => item.Ticket).OrderBy(item => item.TripSeatId).ToArrayAsync(cancellationToken);
        var tripSeats = await reservations.TripSeats.AsNoTracking()
            .Where(item => reservationSeats.Select(seat => seat.TripSeatId).Contains(item.Id))
            .Select(item => new { item.Id, item.SeatNumber, item.Floor }).ToDictionaryAsync(item => item.Id, cancellationToken);
        var tickets = reservationSeats.Select(item => new CounterSaleTicketResult(item.Id,
            tripSeats.GetValueOrDefault(item.TripSeatId)?.SeatNumber ?? 0, item.Ticket!.Code, "Issued",
            item.Passenger?.FirstNames ?? "", item.Passenger?.LastNames ?? "", item.Passenger?.Dni,
            tripSeats.GetValueOrDefault(item.TripSeatId)?.Floor ?? 1, item.Passenger?.Phone ?? "")).ToArray();
        return new CounterSaleResult(sale.Id, sale.Code, sale.TripId, sale.AgencyId,
            sale.AgentUserId ?? throw new InvalidOperationException("A counter sale must have an agent."),
            sale.UnitPrice, sale.SeatCount, sale.TotalAmount, sale.Currency, sale.Payment.Method,
            sale.Payment.AmountReceived, sale.Payment.Change, sale.Status.ToString(), sale.CreatedAtUtc, tickets);
    }

    private async Task<long> NextValueAsync(DbTransaction transaction, string sequence, CancellationToken cancellationToken)
    {
        await using var command = sales.Database.GetDbConnection().CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"SELECT nextval('{sequence}')";
        var value = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
