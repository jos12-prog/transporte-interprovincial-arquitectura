namespace TransportPlatform.Shared.Contracts.Reservations;

/// <summary>PII-free reservation facts required by the online payment workflow.</summary>
public sealed record OnlineReservationPaymentSummary(
    Guid ReservationId,
    Guid PassengerUserId,
    Guid CompanyId,
    Guid AgencyId,
    Guid TripId,
    string Status,
    DateTimeOffset ExpiresAtUtc,
    int SeatCount,
    decimal TotalAmount,
    string? ContactEmail,
    bool PassengerDetailsComplete,
    bool TripIsScheduled,
    DateTimeOffset DepartureAtUtc = default);

public sealed record OnlinePassengerReservationSummary(
    Guid ReservationId,
    Guid TripId,
    string Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ExpiresAtUtc,
    IReadOnlyList<OnlinePassengerTicketSummary> Tickets,
    DateTimeOffset? DepartureAtUtc = null,
    string Origin = "",
    string Destination = "",
    string VehicleName = "",
    string VehicleModelName = "",
    decimal Price = 0,
    DateTimeOffset? ArrivalAtUtc = null,
    string CompanyName = "",
    string AgencyName = "",
    string AgencyCity = "",
    string ContactPhone = "",
    string ContactEmail = "");

public sealed record OnlinePassengerTicketSummary(
    Guid ReservationSeatId,
    int SeatNumber,
    int Floor,
    string? TicketCode,
    string Status,
    string? DocumentType = null,
    string? DocumentNumber = null,
    string FirstNames = "",
    string LastNames = "",
    string PassengerKey = "");

/// <summary>Pasaje emitido de una reserva digital propia con los datos necesarios para el PDF agrupado por pasajero.</summary>
public sealed record OnlineReservationTicket(
    Guid ReservationSeatId,
    int SeatNumber,
    int Floor,
    string TicketCode,
    string? DocumentType,
    string? DocumentNumber,
    string FirstNames,
    string LastNames,
    string PassengerKey);

/// <summary>Reserva digital propia con todos sus pasajes emitidos y los datos del viaje para el PDF.</summary>
public sealed record OnlineReservationTicketsDetails(
    Guid ReservationId,
    Guid TripId,
    Guid AgencyId,
    string CompanyName,
    string Origin,
    string Destination,
    DateTimeOffset DepartureAtUtc,
    string VehicleName,
    string VehicleModelName,
    string TerminalName,
    IReadOnlyList<OnlineReservationTicket> Tickets);

public sealed record OnlinePassengerTicketPdfDetails(
    Guid ReservationId,
    Guid TripId,
    Guid AgencyId,
    string CompanyName,
    string Origin,
    string Destination,
    DateTimeOffset DepartureAtUtc,
    string VehicleName,
    string VehicleModelName,
    string TerminalName,
    string TicketCode,
    string PassengerFirstNames,
    string PassengerLastNames,
    string? DocumentNumber,
    int SeatNumber,
    int Floor);

public sealed record ConfirmOnlineReservationRequest(
    Guid ReservationId,
    Guid PassengerUserId,
    DateTimeOffset ConfirmedAtUtc);

public sealed record ConfirmedOnlineReservation(
    Guid ReservationId,
    IReadOnlyList<Guid> ReservationSeatIds,
    IReadOnlyList<string> TicketCodes,
    OnlineSaleNotificationSnapshot? Notification = null);

/// <summary>Minimal consented data required to deliver an online sale notification; excludes documents and email.</summary>
public sealed record OnlineSaleNotificationSnapshot(
    bool WhatsappConsent,
    DateTimeOffset? WhatsappConsentAtUtc,
    string? PassengerFirstName,
    string? ContactPhone,
    string Origin,
    string Destination,
    DateTimeOffset DepartureAtUtc,
    IReadOnlyList<int> SeatNumbers);

public sealed record ReleaseOnlineReservationRequest(
    Guid ReservationId,
    Guid PassengerUserId,
    string HoldToken,
    DateTimeOffset ReleasedAtUtc);
