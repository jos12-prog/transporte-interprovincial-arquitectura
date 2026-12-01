using TransportPlatform.Modules.SalesPayments.Domain.Enums;
using TransportPlatform.Shared.Contracts.Modules;

namespace TransportPlatform.Modules.SalesPayments.Application.Contracts;

public sealed record CounterSalePassengerInput(string? Dni, string FirstNames, string LastNames, string Phone);

public sealed record CounterSaleActor(Guid UserId, Guid CompanyId, string Role, IReadOnlySet<Guid> AgencyIds);

public sealed record CounterSaleTripSnapshot(
    Guid TripId,
    Guid CompanyId,
    Guid AgencyId,
    DateTimeOffset DepartureAtUtc,
    decimal Price,
    string Currency,
    bool IsScheduled,
    string Origin = "",
    string Destination = "",
    DateTimeOffset ArrivalAtUtc = default);

public sealed record CreateCounterSaleRequest(
    Guid ClientRequestId,
    Guid TripId,
    IReadOnlyList<Guid> TripSeatIds,
    IReadOnlyList<CounterSalePassengerInput> Passengers,
    PaymentMethod PaymentMethod,
    decimal? AmountReceived,
    string? OperationCode,
    bool WhatsappConsent = false);

public sealed record CounterSaleTicketResult(
    Guid ReservationSeatId,
    int SeatNumber,
    string Code,
    string Status,
    string PassengerFirstNames = "",
    string PassengerLastNames = "",
    string? PassengerDni = null,
    int Floor = 1,
    string PassengerPhone = "");

public sealed record CounterSaleResult(
    Guid SaleId,
    string SaleCode,
    Guid TripId,
    Guid AgencyId,
    Guid AgentUserId,
    decimal UnitPrice,
    int SeatCount,
    decimal TotalAmount,
    string Currency,
    PaymentMethod PaymentMethod,
    decimal? AmountReceived,
    decimal Change,
    string Status,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<CounterSaleTicketResult> Tickets);

public sealed record CounterDeparture(
    Guid TripId,
    string Origin,
    string Destination,
    DateTimeOffset DepartureAtUtc,
    DateTimeOffset ArrivalAtUtc,
    string VehicleDisplayName,
    string VehicleModelName,
    decimal Price,
    string Currency,
    int OccupiedSeats,
    int AvailableSeats,
    int Capacity,
    bool IsCancelled);

public sealed record CounterSalesSummary(
    decimal TotalSold,
    string Currency,
    int IssuedTickets,
    IReadOnlyDictionary<PaymentMethod, decimal> TotalsByMethod,
    DateTimeOffset? NextDepartureAtUtc);

public sealed record CounterSalesQuery(Guid AgencyId, Guid AgentUserId, DateOnly Date, string? Status, PaymentMethod? Method);

public sealed record CounterSaleListItem(
    Guid SaleId,
    string SaleCode,
    DateTimeOffset CreatedAtUtc,
    string MainPassenger,
    Guid TripId,
    DateTimeOffset DepartureAtUtc,
    string Destination,
    IReadOnlyList<int> SeatNumbers,
    PaymentMethod Method,
    decimal TotalAmount,
    string Currency,
    string Status);

public sealed record CounterSaleDetail(CounterSaleResult Sale, IReadOnlyList<CounterSaleListItem> Items);

public sealed record CounterSalesDayResult(
    DateOnly Date,
    IReadOnlyList<CounterSaleListItem> Sales,
    decimal TotalSold,
    string Currency,
    IReadOnlyDictionary<PaymentMethod, decimal> TotalsByMethod,
    int TicketsIssued);

public interface ICounterSaleTransactionCoordinator
{
    Task<CounterSaleResult?> FindExistingAsync(Guid agencyId, Guid clientRequestId, CancellationToken cancellationToken = default);

    Task<CounterSaleResult> CreateAsync(
        Guid companyId,
        Guid agencyId,
        Guid agentUserId,
        CreateCounterSaleRequest request,
        IReservationsCounterSalesApi reservationsApi,
        CancellationToken cancellationToken = default);
}

public interface ICounterSaleTripReader
{
    Task<CounterSaleTripSnapshot?> GetTripAsync(Guid tripId, CancellationToken cancellationToken = default);
}

public interface ICounterSalesReadRepository
{
    Task<(IReadOnlyList<CounterDeparture> Departures, CounterSalesSummary Summary)> GetDeparturesAsync(
        Guid agencyId,
        Guid agentUserId,
        DateOnly date,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CounterSaleListItem>> GetSalesAsync(CounterSalesQuery query, CancellationToken cancellationToken = default);

    Task<CounterSaleDetail?> GetSaleAsync(Guid saleId, Guid agencyId, Guid agentUserId, CancellationToken cancellationToken = default);
}

public sealed class CounterSaleValidationException(string message) : Exception(message);
public sealed class CounterSaleNotFoundException(string message) : Exception(message);
public sealed class CounterSaleConflictException(string message) : Exception(message);
