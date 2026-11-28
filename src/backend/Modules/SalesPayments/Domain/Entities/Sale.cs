using TransportPlatform.Modules.SalesPayments.Domain.Enums;

namespace TransportPlatform.Modules.SalesPayments.Domain.Entities;

public sealed class Sale
{
    public const string CurrencyCode = "PEN";
    public const int MaximumSeats = 10;

    public Guid Id { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public Guid CompanyId { get; private set; }
    public Guid AgencyId { get; private set; }
    public Guid TripId { get; private set; }
    public Guid AgentUserId { get; private set; }
    public Guid ReservationId { get; private set; }
    public Guid ClientRequestId { get; private set; }
    public int SeatCount { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal TotalAmount { get; private set; }
    public string Currency { get; private set; } = CurrencyCode;
    public SaleStatus Status { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public Payment Payment { get; private set; } = null!;

    private Sale()
    {
    }

    private Sale(
        Guid id,
        string code,
        Guid companyId,
        Guid agencyId,
        Guid tripId,
        Guid agentUserId,
        Guid reservationId,
        Guid clientRequestId,
        decimal unitPrice,
        int seatCount,
        PaymentMethod paymentMethod,
        decimal? amountReceived,
        string? operationCode,
        DateTimeOffset createdAtUtc)
    {
        if (new[] { id, companyId, agencyId, tripId, agentUserId, reservationId, clientRequestId }.Any(value => value == Guid.Empty))
        {
            throw new ArgumentException("Sale, tenant, trip, agent, reservation, and idempotency identifiers are required.");
        }

        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("A sale code is required.", nameof(code));
        }

        if (seatCount is < 1 or > MaximumSeats)
        {
            throw new ArgumentOutOfRangeException(nameof(seatCount), $"A counter sale must contain between 1 and {MaximumSeats} seats.");
        }

        if (unitPrice <= 0 || decimal.Round(unitPrice, 2) != unitPrice)
        {
            throw new ArgumentOutOfRangeException(nameof(unitPrice), "Trip price must be positive and use PEN cents.");
        }

        Id = id;
        Code = code.Trim();
        CompanyId = companyId;
        AgencyId = agencyId;
        TripId = tripId;
        AgentUserId = agentUserId;
        ReservationId = reservationId;
        ClientRequestId = clientRequestId;
        SeatCount = seatCount;
        UnitPrice = unitPrice;
        TotalAmount = unitPrice * seatCount;
        Currency = CurrencyCode;
        Status = SaleStatus.Issued;
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
        Payment = new Payment(Id, paymentMethod, TotalAmount, amountReceived, operationCode, createdAtUtc);
    }

    public static Sale Create(
        Guid id,
        string code,
        Guid companyId,
        Guid agencyId,
        Guid tripId,
        Guid agentUserId,
        Guid reservationId,
        Guid clientRequestId,
        decimal unitPrice,
        int seatCount,
        PaymentMethod paymentMethod,
        DateTimeOffset createdAtUtc,
        decimal? amountReceived = null,
        string? operationCode = null) =>
        new(id, code, companyId, agencyId, tripId, agentUserId, reservationId, clientRequestId,
            unitPrice, seatCount, paymentMethod, amountReceived, operationCode, createdAtUtc);
}
