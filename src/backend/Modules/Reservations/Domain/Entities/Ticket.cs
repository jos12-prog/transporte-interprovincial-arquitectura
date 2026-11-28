using TransportPlatform.Modules.Reservations.Domain.Enums;

namespace TransportPlatform.Modules.Reservations.Domain.Entities;

public sealed class Ticket
{
    public Guid Id { get; private set; }
    public Guid ReservationSeatId { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public TicketStatus Status { get; private set; }
    public DateTimeOffset IssuedAtUtc { get; private set; }

    private Ticket()
    {
    }

    internal Ticket(Guid reservationSeatId, string code, DateTimeOffset issuedAt)
    {
        if (reservationSeatId == Guid.Empty)
        {
            throw new ArgumentException("A reservation seat is required.", nameof(reservationSeatId));
        }

        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("A ticket code is required.", nameof(code));
        }

        Id = Guid.NewGuid();
        ReservationSeatId = reservationSeatId;
        Code = code.Trim();
        Status = TicketStatus.Issued;
        IssuedAtUtc = issuedAt.ToUniversalTime();
    }

}
