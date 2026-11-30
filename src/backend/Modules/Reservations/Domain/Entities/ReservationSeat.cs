using TransportPlatform.Modules.Reservations.Domain.Enums;

namespace TransportPlatform.Modules.Reservations.Domain.Entities;

public sealed class ReservationSeat
{
    public Guid Id { get; private set; }
    public Guid ReservationId { get; private set; }
    public Guid TripSeatId { get; private set; }
    public ReservationStatus Status { get; private set; }
    public PassengerDetails? Passenger { get; private set; }
    public Ticket? Ticket { get; private set; }

    private ReservationSeat()
    {
    }

    internal ReservationSeat(Guid reservationId, Guid tripSeatId, ReservationStatus status = ReservationStatus.Held)
    {
        if (reservationId == Guid.Empty || tripSeatId == Guid.Empty)
        {
            throw new ArgumentException("Reservation and trip seat identifiers are required.");
        }

        Id = Guid.NewGuid();
        ReservationId = reservationId;
        TripSeatId = tripSeatId;
        Status = status;
    }

    internal void TransitionTo(ReservationStatus status)
    {
        if (Status != ReservationStatus.Held || status is not (ReservationStatus.Confirmed or ReservationStatus.Expired or ReservationStatus.Cancelled))
        {
            throw new InvalidOperationException($"Reservation seat cannot transition from {Status} to {status}.");
        }

        Status = status;
    }

    public void AssignPassenger(PassengerDetails passenger)
    {
        ArgumentNullException.ThrowIfNull(passenger);
        if (Status != ReservationStatus.Confirmed || Passenger is not null)
        {
            throw new InvalidOperationException("Passenger details can only be assigned once to a confirmed reservation seat.");
        }

        Passenger = passenger;
    }

    public void UpdatePassengerDuringHold(PassengerDetails passenger)
    {
        ArgumentNullException.ThrowIfNull(passenger);
        if (Status != ReservationStatus.Held || Ticket is not null)
        {
            throw new InvalidOperationException("Passenger details can only be edited while the seat is held and before a ticket is issued.");
        }

        Passenger = passenger;
    }

    internal void ConfirmAfterLatePayment()
    {
        if (Status != ReservationStatus.Expired)
            throw new InvalidOperationException($"Reservation seat cannot transition from {Status} after a late payment.");
        Status = ReservationStatus.Confirmed;
    }

    public Ticket IssueTicket(string code, DateTimeOffset issuedAt)
    {
        if (Status != ReservationStatus.Confirmed || Passenger is null || Ticket is not null)
        {
            throw new InvalidOperationException("A ticket requires a confirmed seat with passenger details and can only be issued once.");
        }

        Ticket = new Ticket(Id, code, issuedAt);
        return Ticket;
    }
}
