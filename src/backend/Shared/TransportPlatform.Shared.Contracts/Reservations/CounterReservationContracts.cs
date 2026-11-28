namespace TransportPlatform.Shared.Contracts.Reservations;

public sealed record CounterSeatPassenger(Guid TripSeatId, string TicketCode, string? Dni, string FirstNames, string LastNames, string Phone);

public sealed record ConfirmCounterReservationRequest(
    Guid ReservationId,
    Guid CompanyId,
    Guid AgencyId,
    Guid TripId,
    DateTimeOffset ConfirmedAtUtc,
    IReadOnlyList<CounterSeatPassenger> Seats);

public sealed record ConfirmedCounterReservation(Guid ReservationId, IReadOnlyList<Guid> ReservationSeatIds, IReadOnlyList<string> TicketCodes);

public sealed record CounterReservationSeatSummary(
    Guid ReservationSeatId,
    int SeatNumber,
    string TicketCode,
    string PassengerFullName,
    string? PassengerDni = null,
    string PassengerFirstNames = "",
    string PassengerLastNames = "",
    int Floor = 1);

public sealed record CounterReservationSummary(Guid ReservationId, IReadOnlyList<CounterReservationSeatSummary> Seats);
