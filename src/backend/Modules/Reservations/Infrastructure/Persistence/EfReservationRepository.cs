using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using TransportPlatform.Modules.Reservations.Application.Contracts;
using TransportPlatform.Modules.Reservations.Domain.Entities;
using TransportPlatform.Modules.Reservations.Domain.Enums;
using TransportPlatform.Shared.Contracts.Modules;

namespace TransportPlatform.Modules.Reservations.Infrastructure.Persistence;

internal sealed class EfReservationRepository(ReservationsDbContext dbContext, ITripReservationGuard? tripGuard = null) : IReservationRepository
{
    public async Task<IReadOnlyList<TripSeat>?> GetTripSeatsAsync(Guid tripId, CancellationToken cancellationToken = default) =>
        await dbContext.TripSeats.AsNoTracking()
            .Where(seat => seat.TripId == tripId)
            .OrderBy(seat => seat.SeatNumber)
            .ToArrayAsync(cancellationToken);

    public async Task CreateHoldAsync(Reservation reservation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reservation);
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            if (tripGuard is not null && !await tripGuard.LockActiveTripAsync(reservation.TripId, transaction.GetDbTransaction(), cancellationToken))
                throw new ReservationConflictException("El viaje ya partió o no está disponible.");
            var ids = reservation.Seats.Select(seat => seat.TripSeatId).Order().ToArray();
            var lockedSeats = await dbContext.TripSeats
                .FromSqlInterpolated($"SELECT * FROM reservations.trip_seats WHERE id = ANY ({ids}) ORDER BY id FOR UPDATE")
                .ToListAsync(cancellationToken);

            if (lockedSeats.Count != ids.Length || lockedSeats.Any(seat =>
                    seat.TripId != reservation.TripId ||
                    seat.CompanyId != reservation.CompanyId ||
                    seat.AgencyId != reservation.AgencyId))
            {
                throw new ReservationNotFoundException("Alguno de los asientos ya no existe en este viaje. Vuelve a elegir tus asientos.");
            }

            if (lockedSeats.Any(seat => seat.Status != TripSeatStatus.Available))
            {
                throw new ReservationConflictException("El asiento ya no está disponible. Elige otro.");
            }

            foreach (var seat in lockedSeats)
            {
                seat.Hold();
            }

            await dbContext.Reservations.AddAsync(reservation, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new ReservationConflictException("El asiento ya no está disponible. Elige otro.");
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public Task<Reservation?> GetOwnedReservationForCheckoutAsync(Guid reservationId, Guid passengerUserId,
        CancellationToken cancellationToken = default) =>
        dbContext.Reservations.Include(item => item.Seats)
            .SingleOrDefaultAsync(item => item.Id == reservationId && item.PassengerUserId == passengerUserId, cancellationToken);

    public Task SaveCheckoutChangesAsync(CancellationToken cancellationToken = default) => dbContext.SaveChangesAsync(cancellationToken);

    public async Task<bool> CancelHoldAsync(
        Guid reservationId,
        Guid passengerUserId,
        string holdTokenHash,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var locked = await dbContext.Reservations
                .FromSqlInterpolated($"SELECT * FROM reservations.reservations WHERE id = {reservationId} FOR UPDATE")
                .SingleOrDefaultAsync(cancellationToken);
            if (locked is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return false;
            }

            var reservation = await dbContext.Reservations
                .Include(item => item.Seats)
                .SingleAsync(item => item.Id == reservationId, cancellationToken);
            if (reservation.PassengerUserId != passengerUserId || reservation.HoldTokenHash is not { } storedHoldTokenHash ||
                !FixedTimeHashEquals(storedHoldTokenHash, holdTokenHash))
            {
                await transaction.RollbackAsync(cancellationToken);
                return false;
            }

            if (reservation.Status != ReservationStatus.Held || reservation.ExpiresAtUtc <= nowUtc)
            {
                throw new ReservationConflictException("La retención ya no está activa. Vuelve a elegir tus asientos.");
            }

            var seatIds = reservation.Seats.Select(item => item.TripSeatId).Order().ToArray();
            var seats = await dbContext.TripSeats
                .FromSqlInterpolated($"SELECT * FROM reservations.trip_seats WHERE id = ANY ({seatIds}) ORDER BY id FOR UPDATE")
                .ToListAsync(cancellationToken);
            if (seats.Count != seatIds.Length || seats.Any(seat => seat.Status != TripSeatStatus.Held))
            {
                throw new ReservationConflictException("Los asientos retenidos cambiaron de estado. Vuelve a elegir tus asientos.");
            }

            reservation.Cancel();
            foreach (var seat in seats)
            {
                seat.ReleaseHold();
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<IReadOnlyList<Guid>> GetExpiredHoldReservationIdsAsync(DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default) => await dbContext.Reservations.AsNoTracking()
        .Where(reservation => reservation.Status == ReservationStatus.Held && reservation.ExpiresAtUtc <= nowUtc)
        .Select(reservation => reservation.Id)
        .ToArrayAsync(cancellationToken);

    public Task<int> ExpireHoldsAsync(DateTimeOffset nowUtc, CancellationToken cancellationToken = default) =>
        ExpireHoldsAsync(nowUtc, [], cancellationToken);

    public async Task<int> ExpireHoldsAsync(DateTimeOffset nowUtc,
        IReadOnlyCollection<Guid> reservationsWithPendingPayment, CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var pendingIds = reservationsWithPendingPayment.Distinct().ToArray();
            var expired = await dbContext.Reservations
                .FromSqlInterpolated($"SELECT * FROM reservations.reservations WHERE status = 'Held' AND expires_at_utc <= {nowUtc} AND NOT (id = ANY ({pendingIds})) ORDER BY expires_at_utc, id FOR UPDATE SKIP LOCKED")
                .ToListAsync(cancellationToken);

            foreach (var reservation in expired)
            {
                await dbContext.Entry(reservation).Collection(item => item.Seats).LoadAsync(cancellationToken);
                var seatIds = reservation.Seats.Select(item => item.TripSeatId).Order().ToArray();
                var seats = await dbContext.TripSeats
                    .FromSqlInterpolated($"SELECT * FROM reservations.trip_seats WHERE id = ANY ({seatIds}) ORDER BY id FOR UPDATE")
                    .ToListAsync(cancellationToken);

                if (seats.Count != seatIds.Length || seats.Any(seat => seat.Status != TripSeatStatus.Held))
                {
                    throw new ReservationConflictException("Los asientos retenidos cambiaron de estado. Vuelve a elegir tus asientos.");
                }

                reservation.Expire(nowUtc);
                foreach (var seat in seats)
                {
                    seat.ReleaseHold();
                }
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return expired.Count;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private static bool FixedTimeHashEquals(string expected, string supplied) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(supplied));

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
