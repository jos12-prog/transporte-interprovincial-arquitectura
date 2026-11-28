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

public interface ITicketPdfGenerator
{
    byte[] Generate(CounterSalePdfData data);
}
