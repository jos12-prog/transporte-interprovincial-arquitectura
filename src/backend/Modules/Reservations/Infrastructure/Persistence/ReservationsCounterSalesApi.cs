using Microsoft.EntityFrameworkCore;
using TransportPlatform.Modules.Reservations.Domain.Entities;
using TransportPlatform.Modules.Reservations.Domain.Enums;
using TransportPlatform.Shared.Contracts.Modules;
using TransportPlatform.Shared.Contracts.Reservations;

namespace TransportPlatform.Modules.Reservations.Infrastructure.Persistence;

public sealed class ReservationsCounterSalesApi(ReservationsDbContext dbContext) : IReservationsCounterSalesApi
{
    public async Task<CounterReservationSummary?> GetCounterReservationSummaryAsync(Guid reservationId, CancellationToken cancellationToken = default)
    {
        var seats = await dbContext.ReservationSeats.AsNoTracking()
            .Where(item => item.ReservationId == reservationId && item.Status == ReservationStatus.Confirmed)
            .Include(item => item.Ticket)
            .OrderBy(item => item.TripSeatId)
            .ToArrayAsync(cancellationToken);
        if (seats.Length == 0)
        {
            return null;
        }

        var tripSeatIds = seats.Select(item => item.TripSeatId).ToArray();
        var numbers = await dbContext.TripSeats.AsNoTracking().Where(item => tripSeatIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, item => new { item.SeatNumber, item.Floor }, cancellationToken);
        return new CounterReservationSummary(reservationId, seats.Select(item => new CounterReservationSeatSummary(
            item.Id, numbers[item.TripSeatId].SeatNumber, item.Ticket!.Code,
            string.Concat(item.Passenger!.FirstNames, " ", item.Passenger.LastNames), item.Passenger.Dni,
            item.Passenger.FirstNames, item.Passenger.LastNames, numbers[item.TripSeatId].Floor)).ToArray());
    }

    public async Task<ConfirmedCounterReservation> ConfirmCounterReservationAsync(
        ConfirmCounterReservationRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.ReservationId == Guid.Empty || request.CompanyId == Guid.Empty || request.AgencyId == Guid.Empty || request.TripId == Guid.Empty ||
            request.Seats is null || request.Seats.Count is < 1 or > Reservation.MaximumSeatsPerHold ||
            request.Seats.Select(item => item.TripSeatId).Distinct().Count() != request.Seats.Count ||
            request.Seats.Any(item => item.TripSeatId == Guid.Empty || string.IsNullOrWhiteSpace(item.TicketCode)))
        {
            throw new ArgumentException("Counter reservation data is invalid.", nameof(request));
        }

        var seatIds = request.Seats.Select(item => item.TripSeatId).ToArray();
        var tripSeats = await dbContext.TripSeats
            .Where(seat => seatIds.Contains(seat.Id))
            .ToListAsync(cancellationToken);
        if (tripSeats.Count != seatIds.Length || tripSeats.Any(seat => seat.TripId != request.TripId ||
            seat.CompanyId != request.CompanyId || seat.AgencyId != request.AgencyId || seat.Status != TripSeatStatus.Available))
        {
            throw new InvalidOperationException("One or more trip seats are no longer available.");
        }

        foreach (var seat in tripSeats)
        {
            seat.Confirm();
        }

        var reservation = Reservation.CreateCounterConfirmed(request.ReservationId, request.CompanyId, request.AgencyId,
            request.TripId, seatIds, request.ConfirmedAtUtc);
        var passengerBySeat = request.Seats.ToDictionary(item => item.TripSeatId);
        foreach (var reservationSeat in reservation.Seats)
        {
            var passenger = passengerBySeat[reservationSeat.TripSeatId];
            reservationSeat.AssignPassenger(new PassengerDetails(passenger.Dni, passenger.FirstNames, passenger.LastNames, passenger.Phone));
            reservationSeat.IssueTicket(passenger.TicketCode, request.ConfirmedAtUtc);
        }

        dbContext.Reservations.Add(reservation);
        await dbContext.SaveChangesAsync(cancellationToken);
        return new ConfirmedCounterReservation(reservation.Id, reservation.Seats.Select(item => item.Id).ToArray(),
            reservation.Seats.Select(item => item.Ticket!.Code).ToArray());
    }
}
