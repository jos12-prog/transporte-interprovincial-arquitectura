using TransportPlatform.Modules.SalesPayments.Domain.Enums;

namespace TransportPlatform.Modules.SalesPayments.Domain.Entities;

public sealed class Payment
{
    public Guid Id { get; private set; }
    public Guid? SaleId { get; private set; }
    public Guid? ReservationId { get; private set; }
    public Guid? PassengerUserId { get; private set; }
    public Guid? ClientRequestId { get; private set; }
    public string? ProviderOrderId { get; private set; }
    public string? ProviderPaymentId { get; private set; }
    public PaymentMethod Method { get; private set; }
    public PaymentStatus Status { get; private set; }
    public decimal Amount { get; private set; }
    public decimal? AmountReceived { get; private set; }
    public decimal Change { get; private set; }
    public string? OperationCode { get; private set; }
    public DateTimeOffset? ApprovedAtUtc { get; private set; }
    public string? UserMessage { get; private set; }

    private Payment()
    {
    }

    internal Payment(
        Guid saleId,
        PaymentMethod method,
        decimal amount,
        decimal? amountReceived,
        string? operationCode,
        DateTimeOffset approvedAtUtc)
    {
        if (saleId == Guid.Empty)
        {
            throw new ArgumentException("A sale identifier is required.", nameof(saleId));
        }

        ValidateForSale(method, amount, amountReceived, operationCode);
        Change = method == PaymentMethod.Cash ? amountReceived!.Value - amount : 0m;

        Id = Guid.NewGuid();
        SaleId = saleId;
        CreatedAtUtc = approvedAtUtc.ToUniversalTime();
        Method = method;
        Status = PaymentStatus.Approved;
        Amount = amount;
        AmountReceived = amountReceived;
        OperationCode = string.IsNullOrWhiteSpace(operationCode) ? null : operationCode.Trim();
        ApprovedAtUtc = approvedAtUtc.ToUniversalTime();
    }

    private Payment(Guid reservationId, Guid passengerUserId, Guid clientRequestId, decimal amount, DateTimeOffset createdAtUtc)
    {
        if (reservationId == Guid.Empty || passengerUserId == Guid.Empty || clientRequestId == Guid.Empty)
        {
            throw new ArgumentException("Reservation, passenger and idempotency identifiers are required.");
        }

        ValidateAmount(amount);
        Id = Guid.NewGuid();
        ReservationId = reservationId;
        PassengerUserId = passengerUserId;
        ClientRequestId = clientRequestId;
        Method = PaymentMethod.Card;
        Status = PaymentStatus.Pending;
        Amount = amount;
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
    }

    public DateTimeOffset? CreatedAtUtc { get; private set; }

    public static Payment CreateOnlineAttempt(Guid reservationId, Guid passengerUserId, Guid clientRequestId,
        decimal amount, DateTimeOffset createdAtUtc) =>
        new(reservationId, passengerUserId, clientRequestId, amount, createdAtUtc);

    public void RecordPendingProviderIds(string orderId, string? paymentId)
    {
        if (Status != PaymentStatus.Pending || string.IsNullOrWhiteSpace(orderId))
            throw new InvalidOperationException("A provider order id can only be recorded for a pending payment.");
        SetProviderIds(orderId, paymentId);
    }

    public void Approve(string orderId, string paymentId, DateTimeOffset approvedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(orderId) || string.IsNullOrWhiteSpace(paymentId))
            throw new ArgumentException("Provider order and payment identifiers are required.", nameof(orderId));
        var normalizedOrderId = orderId.Trim();
        var normalizedPaymentId = paymentId.Trim();
        if (Status == PaymentStatus.Approved && string.Equals(ProviderOrderId, normalizedOrderId, StringComparison.Ordinal) &&
            string.Equals(ProviderPaymentId, normalizedPaymentId, StringComparison.Ordinal))
        {
            return;
        }

        EnsurePending();
        SetProviderIds(normalizedOrderId, normalizedPaymentId);
        Status = PaymentStatus.Approved;
        ApprovedAtUtc = approvedAtUtc.ToUniversalTime();
        UserMessage = null;
    }

    public void Reject(string? orderId, string? paymentId, string userMessage)
    {
        var normalizedOrderId = NormalizeProviderId(orderId);
        var normalizedPaymentId = NormalizeProviderId(paymentId);
        if (Status == PaymentStatus.Rejected && string.Equals(ProviderOrderId, normalizedOrderId, StringComparison.Ordinal) &&
            string.Equals(ProviderPaymentId, normalizedPaymentId, StringComparison.Ordinal))
        {
            return;
        }

        EnsurePending();
        SetProviderIds(normalizedOrderId, normalizedPaymentId);
        Status = PaymentStatus.Rejected;
        UserMessage = RequireMessage(userMessage);
    }

    public void MarkError(string? orderId, string? paymentId, string userMessage)
    {
        var normalizedOrderId = NormalizeProviderId(orderId);
        var normalizedPaymentId = NormalizeProviderId(paymentId);
        if (Status == PaymentStatus.Error && string.Equals(ProviderOrderId, normalizedOrderId, StringComparison.Ordinal) &&
            string.Equals(ProviderPaymentId, normalizedPaymentId, StringComparison.Ordinal))
        {
            return;
        }

        EnsurePending();
        SetProviderIds(normalizedOrderId, normalizedPaymentId);
        Status = PaymentStatus.Error;
        UserMessage = RequireMessage(userMessage);
    }

    public void Refund(string orderId, DateTimeOffset refundedAtUtc)
    {
        if (Status != PaymentStatus.Approved || !string.Equals(ProviderOrderId, orderId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Only the matching approved charge can be refunded.");
        }

        Status = PaymentStatus.Refunded;
        RefundedAtUtc = refundedAtUtc.ToUniversalTime();
    }

    public DateTimeOffset? RefundedAtUtc { get; private set; }

    internal void AttachToSale(Guid saleId)
    {
        if (saleId == Guid.Empty || Status != PaymentStatus.Approved || SaleId is not null)
        {
            throw new InvalidOperationException("Only an approved, unattached digital payment can be assigned to a sale.");
        }

        SaleId = saleId;
    }

    private void EnsurePending()
    {
        if (Status != PaymentStatus.Pending) throw new InvalidOperationException($"Payment cannot change from {Status}.");
    }

    private static string RequireMessage(string message) => string.IsNullOrWhiteSpace(message)
        ? throw new ArgumentException("A user-safe payment message is required.", nameof(message))
        : message.Trim();

    private void SetProviderIds(string? orderId, string? paymentId)
    {
        var normalizedOrderId = NormalizeProviderId(orderId);
        var normalizedPaymentId = NormalizeProviderId(paymentId);
        if (normalizedOrderId is not null && ProviderOrderId is not null && !string.Equals(ProviderOrderId, normalizedOrderId, StringComparison.Ordinal))
            throw new InvalidOperationException("A payment attempt cannot be associated with multiple provider orders.");
        if (normalizedPaymentId is not null && ProviderPaymentId is not null && !string.Equals(ProviderPaymentId, normalizedPaymentId, StringComparison.Ordinal))
            throw new InvalidOperationException("A payment attempt cannot be associated with multiple provider payments.");
        ProviderOrderId ??= normalizedOrderId;
        ProviderPaymentId ??= normalizedPaymentId;
    }

    private static string? NormalizeProviderId(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static void ValidateForSale(PaymentMethod method, decimal amount, decimal? amountReceived, string? operationCode)
    {
        if (!Enum.IsDefined(method))
        {
            throw new ArgumentOutOfRangeException(nameof(method));
        }

        ValidateAmount(amount);

        if (method == PaymentMethod.Card)
        {
            throw new ArgumentException("Card payments are only valid for digital purchases.", nameof(method));
        }

        if (method == PaymentMethod.Cash)
        {
            if (amountReceived is null || amountReceived < amount || decimal.Round(amountReceived.Value, 2) != amountReceived.Value)
            {
                throw new ArgumentException("Cash received must be at least the sale total and use PEN with two decimals.", nameof(amountReceived));
            }

            if (!string.IsNullOrWhiteSpace(operationCode))
            {
                throw new ArgumentException("Cash payments do not use an operation code.", nameof(operationCode));
            }

            return;
        }

        if (amountReceived is not null)
        {
            throw new ArgumentException("Only cash payments accept an amount received.", nameof(amountReceived));
        }

        if (operationCode is null || operationCode.Trim().Length is < 4 or > 30)
        {
            throw new ArgumentException("Yape/Plin and POS require an operation code of 4 to 30 characters.", nameof(operationCode));
        }
    }

    private static void ValidateAmount(decimal amount)
    {
        if (amount <= 0 || decimal.Round(amount, 2) != amount)
            throw new ArgumentOutOfRangeException(nameof(amount), "Payment amount must be positive and use PEN with two decimals.");
    }
}
