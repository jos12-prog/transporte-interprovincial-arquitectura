using TransportPlatform.Modules.Reservations.Domain.Enums;

namespace TransportPlatform.Modules.Reservations.Domain.Entities;

public sealed class Reservation
{
    public const int MaximumSeatsPerHold = 10;
    public static readonly TimeSpan HoldDuration = TimeSpan.FromMinutes(10);

    private readonly List<ReservationSeat> _seats = [];

    public Guid Id { get; private set; }
    public Guid CompanyId { get; private set; }
    public Guid AgencyId { get; private set; }
    public Guid TripId { get; private set; }
    public Guid? PassengerUserId { get; private set; }
    public string? ContactPhone { get; private set; }
    public string? ContactEmail { get; private set; }
    public DateTimeOffset? WhatsappConsentAtUtc { get; private set; }
    public ReservationChannel Channel { get; private set; }
    public ReservationStatus Status { get; private set; }
    public string? HoldTokenHash { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? ExpiresAtUtc { get; private set; }
    public IReadOnlyCollection<ReservationSeat> Seats => _seats.AsReadOnly();

    private Reservation()
    {
    }

    private Reservation(
        Guid id,
        Guid companyId,
        Guid agencyId,
        Guid tripId,
        Guid? passengerUserId,
        ReservationChannel channel,
        ReservationStatus status,
        string? holdTokenHash,
        DateTimeOffset? expiresAtUtc,
        IEnumerable<Guid> tripSeatIds,
        DateTimeOffset createdAt)
    {
        ArgumentNullException.ThrowIfNull(tripSeatIds);
        if (id == Guid.Empty || companyId == Guid.Empty || agencyId == Guid.Empty || tripId == Guid.Empty)
        {
            throw new ArgumentException("Reservation and tenant identifiers are required.");
        }

        var seatIds = tripSeatIds.ToArray();
        if (seatIds.Length is < 1 or > MaximumSeatsPerHold)
        {
            throw new ArgumentOutOfRangeException(nameof(tripSeatIds), $"A hold must contain between 1 and {MaximumSeatsPerHold} seats.");
        }

        if (seatIds.Any(id => id == Guid.Empty) || seatIds.Distinct().Count() != seatIds.Length)
        {
            throw new ArgumentException("Trip seat identifiers must be non-empty and unique.", nameof(tripSeatIds));
        }

        Id = id;
        CompanyId = companyId;
        AgencyId = agencyId;
        TripId = tripId;
        PassengerUserId = passengerUserId;
        Channel = channel;
        Status = status;
        HoldTokenHash = holdTokenHash;
        CreatedAtUtc = createdAt.ToUniversalTime();
        ExpiresAtUtc = expiresAtUtc?.ToUniversalTime();
        _seats.AddRange(seatIds.Select(seatId => new ReservationSeat(Id, seatId, status)));
    }

    public static Reservation CreateDigitalHold(
        Guid id,
        Guid companyId,
        Guid agencyId,
        Guid tripId,
        Guid passengerUserId,
        string holdTokenHash,
        IEnumerable<Guid> tripSeatIds,
        DateTimeOffset createdAt)
    {
        if (passengerUserId == Guid.Empty)
        {
            throw new ArgumentException("A passenger user identifier is required.", nameof(passengerUserId));
        }

        if (string.IsNullOrWhiteSpace(holdTokenHash))
        {
            throw new ArgumentException("A hold token hash is required.", nameof(holdTokenHash));
        }

        var createdAtUtc = createdAt.ToUniversalTime();
        return new Reservation(id, companyId, agencyId, tripId, passengerUserId, ReservationChannel.Digital,
            ReservationStatus.Held, holdTokenHash, createdAtUtc.Add(HoldDuration), tripSeatIds, createdAtUtc);
    }

    public static Reservation CreateCounterConfirmed(
        Guid id,
        Guid companyId,
        Guid agencyId,
        Guid tripId,
        IEnumerable<Guid> tripSeatIds,
        DateTimeOffset createdAt) =>
        new(id, companyId, agencyId, tripId, null, ReservationChannel.Counter,
            ReservationStatus.Confirmed, null, null, tripSeatIds, createdAt);

    public void UpdateContactDetails(string phone, string email, bool whatsappConsent, DateTimeOffset nowUtc)
    {
        if (Channel != ReservationChannel.Digital || Status != ReservationStatus.Held)
        {
            throw new InvalidOperationException("Contact details can only be updated on an active digital hold.");
        }

        if (string.IsNullOrWhiteSpace(phone) || phone.Length != 9 || phone[0] != '9' || phone.Any(character => character is < '0' or > '9'))
        {
            throw new ArgumentException("Contact phone must contain nine digits and start with 9.", nameof(phone));
        }

        if (string.IsNullOrWhiteSpace(email) || !System.Net.Mail.MailAddress.TryCreate(email.Trim(), out _))
        {
            throw new ArgumentException("A valid contact email is required.", nameof(email));
        }

        ContactPhone = phone;
        ContactEmail = email.Trim();
        WhatsappConsentAtUtc = whatsappConsent ? nowUtc.ToUniversalTime() : null;
    }

    public void Confirm()
    {
        if (Channel != ReservationChannel.Digital || Status != ReservationStatus.Held)
        {
            throw new InvalidOperationException($"Reservation cannot transition from {Status} on channel {Channel} to Confirmed.");
        }

        foreach (var seat in _seats)
        {
            seat.TransitionTo(ReservationStatus.Confirmed);
        }

        Status = ReservationStatus.Confirmed;
    }

    public void ConfirmAfterLatePayment()
    {
        if (Channel != ReservationChannel.Digital || Status != ReservationStatus.Expired)
        {
            throw new InvalidOperationException("Only an expired digital reservation can be confirmed after late payment.");
        }

        foreach (var seat in _seats) seat.ConfirmAfterLatePayment();
        Status = ReservationStatus.Confirmed;
    }

    public void Cancel()
    {
        TransitionHeldTo(ReservationStatus.Cancelled);
    }

    public void Expire(DateTimeOffset now)
    {
        if (Status != ReservationStatus.Held)
        {
            throw new InvalidOperationException($"Reservation cannot expire from {Status}.");
        }

        if (ExpiresAtUtc is null || now.ToUniversalTime() < ExpiresAtUtc.Value)
        {
            throw new InvalidOperationException("Reservation cannot expire before its hold duration has elapsed.");
        }

        TransitionHeldTo(ReservationStatus.Expired);
    }

    private void TransitionHeldTo(ReservationStatus status)
    {
        if (Channel != ReservationChannel.Digital || Status != ReservationStatus.Held)
        {
            throw new InvalidOperationException($"Reservation cannot transition from {Status} to {status}.");
        }

        foreach (var seat in _seats)
        {
            seat.TransitionTo(status);
        }

        Status = status;
    }
}
