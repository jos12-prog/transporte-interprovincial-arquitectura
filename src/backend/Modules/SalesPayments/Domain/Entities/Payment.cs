using TransportPlatform.Modules.SalesPayments.Domain.Enums;

namespace TransportPlatform.Modules.SalesPayments.Domain.Entities;

public sealed class Payment
{
    public Guid Id { get; private set; }
    public Guid SaleId { get; private set; }
    public PaymentMethod Method { get; private set; }
    public PaymentStatus Status { get; private set; }
    public decimal Amount { get; private set; }
    public decimal? AmountReceived { get; private set; }
    public decimal Change { get; private set; }
    public string? OperationCode { get; private set; }
    public DateTimeOffset ApprovedAtUtc { get; private set; }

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
        Method = method;
        Status = PaymentStatus.Approved;
        Amount = amount;
        AmountReceived = amountReceived;
        OperationCode = string.IsNullOrWhiteSpace(operationCode) ? null : operationCode.Trim();
        ApprovedAtUtc = approvedAtUtc.ToUniversalTime();
    }

    public static void ValidateForSale(PaymentMethod method, decimal amount, decimal? amountReceived, string? operationCode)
    {
        if (!Enum.IsDefined(method))
        {
            throw new ArgumentOutOfRangeException(nameof(method));
        }

        if (amount <= 0 || decimal.Round(amount, 2) != amount)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Payment amount must be positive and use PEN cents.");
        }

        if (method == PaymentMethod.Cash)
        {
            if (amountReceived is null || amountReceived < amount || decimal.Round(amountReceived.Value, 2) != amountReceived.Value)
            {
                throw new ArgumentException("Cash received must be at least the sale total and use PEN cents.", nameof(amountReceived));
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
}
