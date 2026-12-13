using TransportPlatform.Modules.SalesPayments.Domain.Enums;

namespace TransportPlatform.Modules.SalesPayments.Application.Contracts;

public sealed record TicketPdfItem(
    string Code,
    string PassengerFirstNames,
    string PassengerLastNames,
    string? PassengerDni,
    int SeatNumber,
    int Floor,
    decimal Amount);

public sealed record CounterSalePdfData(
    string SaleCode,
    string CompanyName,
    string Origin,
    string Destination,
    DateTimeOffset DepartureAtUtc,
    PaymentMethod PaymentMethod,
    string AgentName,
    string AgencyName,
    IReadOnlyList<TicketPdfItem> Tickets);

public sealed record DigitalTicketPdfItem(
    string Code,
    string PassengerFirstNames,
    string PassengerLastNames,
    string? DocumentNumber,
    int SeatNumber,
    int Floor,
    decimal Amount);

public sealed record DigitalSalePdfData(
    string SaleCode,
    string CompanyName,
    string Origin,
    string Destination,
    string VehicleName,
    string VehicleModelName,
    DateTimeOffset DepartureAtUtc,
    string TerminalName,
    IReadOnlyList<DigitalTicketPdfItem> Tickets);

/// <summary>Pasaje (un asiento) dentro de la página de un pasajero del PDF agrupado.</summary>
public sealed record GroupedPdfTicket(string Code, int SeatNumber, int Floor);

/// <summary>Una página (o más si hay muchos asientos) del PDF agrupado: un pasajero con sus pasajes.</summary>
public sealed record GroupedPdfPassenger(
    string PassengerKey,
    string FirstNames,
    string LastNames,
    string? DocumentNumber,
    IReadOnlyList<GroupedPdfTicket> Tickets);

/// <summary>Datos del PDF de pasajes por reserva: una página por pasajero y un QR por asiento.</summary>
public sealed record GroupedDigitalSalePdfData(
    string SaleCode,
    string CompanyName,
    string Origin,
    string Destination,
    string VehicleName,
    string VehicleModelName,
    DateTimeOffset DepartureAtUtc,
    string TerminalName,
    bool ShowFloor,
    IReadOnlyList<GroupedPdfPassenger> Passengers);

/// <summary>PDF agrupado listo para generar y nombre de archivo sugerido.</summary>
public sealed record ReservationTicketsPdf(GroupedDigitalSalePdfData Data, string FileName);

public interface ITicketPdfGenerator
{
    byte[] GenerateGrouped(GroupedDigitalSalePdfData data);
    byte[] Generate(CounterSalePdfData data);
    byte[] Generate(DigitalSalePdfData data);
    byte[] GenerateQrSvg(string ticketCode);
}
