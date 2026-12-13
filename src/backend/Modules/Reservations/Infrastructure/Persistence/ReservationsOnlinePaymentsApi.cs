using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TransportPlatform.Modules.Reservations.Application.Contracts;
using TransportPlatform.Modules.Reservations.Application.Services;
using TransportPlatform.Modules.Reservations.Domain.Entities;
using TransportPlatform.Modules.Reservations.Domain.Enums;
using TransportPlatform.Shared.Contracts.Modules;
using TransportPlatform.Shared.Contracts.Reservations;

namespace TransportPlatform.Modules.Reservations.Infrastructure.Persistence;

/// <summary>MI04 implementation of the public reservation contract used by online payments.</summary>
public sealed class ReservationsOnlinePaymentsApi(
    ReservationsDbContext dbContext,
    IReservationRepository reservationRepository,
    ITransportSchedulingApi schedulingApi,
    ICompaniesAgenciesApi companiesApi) : IReservationsOnlinePaymentsApi
{
    public async Task<OnlineReservationPaymentSummary?> GetOwnedPaymentReservationAsync(Guid reservationId,
        Guid passengerUserId, CancellationToken cancellationToken = default)
    {
        var reservation = await dbContext.Reservations.AsNoTracking().Include(item => item.Seats)
            .SingleOrDefaultAsync(item => item.Id == reservationId && item.PassengerUserId == passengerUserId &&
                item.Channel == ReservationChannel.Digital, cancellationToken);
        if (reservation is null) return null;

        var trip = await schedulingApi.GetOnlineTripPaymentDetailsAsync(reservation.TripId, cancellationToken);
        if (trip is null) return null;
        return new OnlineReservationPaymentSummary(reservation.Id, passengerUserId, reservation.CompanyId,
            reservation.AgencyId, reservation.TripId, reservation.Status.ToString(),
            reservation.ExpiresAtUtc ?? reservation.CreatedAtUtc, reservation.Seats.Count,
            trip.Price * reservation.Seats.Count, reservation.ContactEmail,
            !string.IsNullOrWhiteSpace(reservation.ContactPhone) && !string.IsNullOrWhiteSpace(reservation.ContactEmail) &&
            reservation.Seats.All(seat => seat.Passenger is not null), trip.IsScheduled, trip.DepartureAtUtc);
    }

    public async Task<IReadOnlyList<OnlinePassengerReservationSummary>> GetPassengerReservationsAsync(Guid passengerUserId,
        CancellationToken cancellationToken = default)
    {
        if (passengerUserId == Guid.Empty) return [];
        var reservations = await dbContext.Reservations.AsNoTracking()
            .Where(item => item.PassengerUserId == passengerUserId && item.Channel == ReservationChannel.Digital)
            .Include(item => item.Seats).ThenInclude(item => item.Ticket)
            .OrderByDescending(item => item.CreatedAtUtc).ToArrayAsync(cancellationToken);
        var tripSeatIds = reservations.SelectMany(item => item.Seats).Select(item => item.TripSeatId).Distinct().ToArray();
        var tripSeats = await dbContext.TripSeats.AsNoTracking().Where(item => tripSeatIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        var agencies = await companiesApi.GetPublicAgenciesAsync(reservations.Select(item => item.AgencyId).Distinct().ToArray(), cancellationToken);
        var agenciesById = agencies.ToDictionary(item => item.AgencyId);

        var summaries = new List<OnlinePassengerReservationSummary>(reservations.Length);
        foreach (var reservation in reservations)
        {
            var trip = await schedulingApi.GetOnlineTripPaymentDetailsAsync(reservation.TripId, cancellationToken);
            var passengerKeys = PassengerTicketGrouping.KeysBySeat(reservation.Seats.Select(seat => new PassengerGroupingSeat(
                seat.Id, tripSeats.GetValueOrDefault(seat.TripSeatId)?.SeatNumber ?? 0,
                tripSeats.GetValueOrDefault(seat.TripSeatId)?.Floor ?? 1, seat.Passenger?.DocumentType?.ToString(),
                seat.Passenger?.DocumentNumber, seat.Passenger?.FirstNames ?? "", seat.Passenger?.LastNames ?? "")));
            summaries.Add(new OnlinePassengerReservationSummary(reservation.Id, reservation.TripId,
                reservation.Status.ToString(), reservation.CreatedAtUtc, reservation.ExpiresAtUtc,
                reservation.Seats.OrderBy(seat => tripSeats.GetValueOrDefault(seat.TripSeatId)?.SeatNumber)
                    .Select(seat => new OnlinePassengerTicketSummary(seat.Id,
                        tripSeats.GetValueOrDefault(seat.TripSeatId)?.SeatNumber ?? 0,
                        tripSeats.GetValueOrDefault(seat.TripSeatId)?.Floor ?? 1,
                        seat.Ticket?.Code, seat.Status.ToString(), seat.Passenger?.DocumentType?.ToString(),
                        seat.Passenger?.DocumentNumber, seat.Passenger?.FirstNames ?? "", seat.Passenger?.LastNames ?? "",
                        passengerKeys[seat.Id])).ToArray(),
                trip?.DepartureAtUtc, trip?.Origin ?? "", trip?.Destination ?? "", trip?.VehicleName ?? "",
                trip?.VehicleModelName ?? "", trip?.Price ?? 0, trip?.ArrivalAtUtc,
                agenciesById.GetValueOrDefault(reservation.AgencyId)?.CompanyName ?? "",
                agenciesById.GetValueOrDefault(reservation.AgencyId)?.AgencyName ?? "",
                agenciesById.GetValueOrDefault(reservation.AgencyId)?.City ?? "", reservation.ContactPhone ?? "",
                reservation.ContactEmail ?? ""));
        }
        return summaries;
    }

    public async Task<OnlinePassengerTicketPdfDetails?> GetOwnedPassengerTicketPdfDetailsAsync(Guid passengerUserId,
        string ticketCode, CancellationToken cancellationToken = default)
    {
        if (passengerUserId == Guid.Empty || string.IsNullOrWhiteSpace(ticketCode)) return null;
        var ticket = await (from ticketRow in dbContext.Tickets.AsNoTracking()
            join seat in dbContext.ReservationSeats.AsNoTracking() on ticketRow.ReservationSeatId equals seat.Id
            join reservation in dbContext.Reservations.AsNoTracking() on seat.ReservationId equals reservation.Id
            where ticketRow.Code == ticketCode && reservation.PassengerUserId == passengerUserId &&
                reservation.Channel == ReservationChannel.Digital
            select new { ticketRow.Code, Reservation = reservation, Passenger = seat.Passenger, seat.TripSeatId })
            .SingleOrDefaultAsync(cancellationToken);
        if (ticket?.Passenger is null) return null;
        var tripSeat = await dbContext.TripSeats.AsNoTracking().SingleOrDefaultAsync(item => item.Id == ticket.TripSeatId,
            cancellationToken);
        var trip = await schedulingApi.GetOnlineTripPaymentDetailsAsync(ticket.Reservation.TripId, cancellationToken);
        var agency = (await companiesApi.GetPublicAgenciesAsync([ticket.Reservation.AgencyId], cancellationToken)).SingleOrDefault();
        if (tripSeat is null || trip is null || agency is null) return null;
        return new OnlinePassengerTicketPdfDetails(ticket.Reservation.Id, ticket.Reservation.TripId,
            ticket.Reservation.AgencyId, agency.CompanyName, trip.Origin, trip.Destination, trip.DepartureAtUtc,
            trip.VehicleName, trip.VehicleModelName, agency.AgencyName, ticket.Code, ticket.Passenger.FirstNames,
            ticket.Passenger.LastNames, ticket.Passenger.DocumentNumber, tripSeat.SeatNumber, tripSeat.Floor);
    }

    public async Task<OnlineReservationTicketsDetails?> GetOwnedReservationTicketsAsync(Guid passengerUserId,
        Guid reservationId, CancellationToken cancellationToken = default)
    {
        if (passengerUserId == Guid.Empty || reservationId == Guid.Empty) return null;
        var reservation = await dbContext.Reservations.AsNoTracking().Include(item => item.Seats).ThenInclude(item => item.Ticket)
            .SingleOrDefaultAsync(item => item.Id == reservationId && item.PassengerUserId == passengerUserId &&
                item.Channel == ReservationChannel.Digital && item.Status == ReservationStatus.Confirmed, cancellationToken);
        if (reservation is null) return null;
        var issued = reservation.Seats.Where(seat => seat.Ticket is not null && seat.Passenger is not null).ToArray();
        if (issued.Length == 0) return null;

        var tripSeatIds = issued.Select(seat => seat.TripSeatId).ToArray();
        var tripSeats = await dbContext.TripSeats.AsNoTracking().Where(item => tripSeatIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        if (issued.Any(seat => !tripSeats.ContainsKey(seat.TripSeatId))) return null;
        var trip = await schedulingApi.GetOnlineTripPaymentDetailsAsync(reservation.TripId, cancellationToken);
        var agency = (await companiesApi.GetPublicAgenciesAsync([reservation.AgencyId], cancellationToken)).SingleOrDefault();
        if (trip is null || agency is null) return null;

        var groupingSeats = issued.Select(seat => new PassengerGroupingSeat(seat.Id, tripSeats[seat.TripSeatId].SeatNumber,
            tripSeats[seat.TripSeatId].Floor, seat.Passenger!.DocumentType?.ToString(), seat.Passenger.DocumentNumber,
            seat.Passenger.FirstNames, seat.Passenger.LastNames));
        var keys = PassengerTicketGrouping.KeysBySeat(groupingSeats);
        var tickets = issued.OrderBy(seat => tripSeats[seat.TripSeatId].SeatNumber).ThenBy(seat => tripSeats[seat.TripSeatId].Floor)
            .Select(seat => new OnlineReservationTicket(seat.Id, tripSeats[seat.TripSeatId].SeatNumber,
                tripSeats[seat.TripSeatId].Floor, seat.Ticket!.Code, seat.Passenger!.DocumentType?.ToString(),
                seat.Passenger.DocumentNumber, seat.Passenger.FirstNames, seat.Passenger.LastNames, keys[seat.Id])).ToArray();
        return new OnlineReservationTicketsDetails(reservation.Id, reservation.TripId, reservation.AgencyId,
            agency.CompanyName, trip.Origin, trip.Destination, trip.DepartureAtUtc, trip.VehicleName, trip.VehicleModelName,
            agency.AgencyName, tickets);
    }

    public async Task<ConfirmedOnlineReservation> ConfirmOwnedReservationAsync(ConfirmOnlineReservationRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.ReservationId == Guid.Empty || request.PassengerUserId == Guid.Empty)
            throw new ArgumentException("Reservation and passenger identifiers are required.", nameof(request));

        var locked = await dbContext.Reservations
            .FromSqlInterpolated($"SELECT * FROM reservations.reservations WHERE id = {request.ReservationId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
        if (locked is null || locked.PassengerUserId != request.PassengerUserId || locked.Channel != ReservationChannel.Digital)
            throw new ReservationNotFoundException("Reservation was not found.");
        var reservation = await dbContext.Reservations.Include(item => item.Seats).ThenInclude(item => item.Ticket)
            .SingleAsync(item => item.Id == request.ReservationId, cancellationToken);

        if (reservation.Status == ReservationStatus.Confirmed)
            return await ToConfirmedAsync(reservation, cancellationToken);
        if (reservation.Status is not (ReservationStatus.Held or ReservationStatus.Expired))
            throw new ReservationConflictException("The reservation cannot be confirmed in its current state.");

        var seatIds = reservation.Seats.Select(item => item.TripSeatId).Order().ToArray();
        var tripSeats = await dbContext.TripSeats
            .FromSqlInterpolated($"SELECT * FROM reservations.trip_seats WHERE id = ANY ({seatIds}) ORDER BY id FOR UPDATE")
            .ToArrayAsync(cancellationToken);
        if (tripSeats.Length != seatIds.Length)
            throw new ReservationNotFoundException("One or more reserved seats were not found.");

        if (reservation.Status == ReservationStatus.Held)
        {
            if (tripSeats.Any(item => item.Status != TripSeatStatus.Held))
                throw new ReservationConflictException("The held seats are no longer available.");
            reservation.Confirm();
            foreach (var tripSeat in tripSeats) tripSeat.ConfirmHeld();
        }
        else
        {
            if (tripSeats.Any(item => item.Status != TripSeatStatus.Available))
                throw new ReservationConflictException("The reserved seats are no longer available; payment must be refunded.");
            reservation.ConfirmAfterLatePayment();
            foreach (var tripSeat in tripSeats) tripSeat.Confirm();
        }

        foreach (var reservationSeat in reservation.Seats)
        {
            if (reservationSeat.Passenger is null)
                throw new ReservationConflictException("Passenger details are incomplete.");
            if (reservationSeat.Ticket is null)
                reservationSeat.IssueTicket(await NextTicketCodeAsync(cancellationToken), request.ConfirmedAtUtc);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return await ToConfirmedAsync(reservation, cancellationToken);
    }

    public Task<bool> ReleaseOwnedReservationAsync(ReleaseOnlineReservationRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.ReservationId == Guid.Empty || request.PassengerUserId == Guid.Empty || string.IsNullOrWhiteSpace(request.HoldToken))
            return Task.FromResult(false);
        var tokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(request.HoldToken)));
        return reservationRepository.CancelHoldAsync(request.ReservationId, request.PassengerUserId,
            tokenHash, request.ReleasedAtUtc.ToUniversalTime(), cancellationToken);
    }

    private async Task<string> NextTicketCodeAsync(CancellationToken cancellationToken)
    {
        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        if (dbContext.Database.CurrentTransaction is { } transaction)
            command.Transaction = transaction.GetDbTransaction();
        command.CommandText = "SELECT nextval('reservations.ticket_code_seq')";
        var value = await command.ExecuteScalarAsync(cancellationToken);
        return $"RA-T{Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture):D6}";
    }

    private async Task<ConfirmedOnlineReservation> ToConfirmedAsync(Reservation reservation,
        CancellationToken cancellationToken)
    {
        var seats = reservation.Seats.OrderBy(item => item.TripSeatId).ToArray();
        var tripSeatIds = seats.Select(item => item.TripSeatId).ToArray();
        var tripSeats = await dbContext.TripSeats.AsNoTracking()
            .Where(item => tripSeatIds.Contains(item.Id))
            .OrderBy(item => item.SeatNumber)
            .ToArrayAsync(cancellationToken);
        var trip = await schedulingApi.GetOnlineTripPaymentDetailsAsync(reservation.TripId, cancellationToken);
        var snapshot = trip is null ? null : OnlineSaleNotificationSnapshotFactory.Create(reservation, trip,
            tripSeats.Select(item => (item.SeatNumber, seats.FirstOrDefault(seat => seat.TripSeatId == item.Id)
                ?.Passenger?.FirstNames)));

        return new ConfirmedOnlineReservation(reservation.Id,
            seats.Select(item => item.Id).ToArray(),
            seats.Select(item => item.Ticket?.Code ?? string.Empty).ToArray(), snapshot);
    }
}
