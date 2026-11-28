using TransportPlatform.Modules.SalesPayments.Domain.Entities;
using TransportPlatform.Modules.SalesPayments.Domain.Enums;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class SalesPaymentDomainTests
{
    [Fact]
    public void CashSaleCalculatesPenTotalAndChange()
    {
        var sale = CreateSale(PaymentMethod.Cash, amountReceived: 100m);

        Assert.Equal(80m, sale.TotalAmount);
        Assert.Equal("PEN", sale.Currency);
        Assert.Equal(SaleStatus.Issued, sale.Status);
        Assert.Equal(PaymentStatus.Approved, sale.Payment.Status);
        Assert.Equal(100m, sale.Payment.AmountReceived);
        Assert.Equal(20m, sale.Payment.Change);
        Assert.Equal(80m, sale.Payment.Amount);
    }

    [Fact]
    public void CashSaleRejectsInsufficientOrFractionalReceivedAmount()
    {
        Assert.Throws<ArgumentException>(() => CreateSale(PaymentMethod.Cash, amountReceived: 79.99m));
        Assert.Throws<ArgumentException>(() => CreateSale(PaymentMethod.Cash, amountReceived: 80.001m));
    }

    [Theory]
    [InlineData(PaymentMethod.YapePlin, "YAPE-1234")]
    [InlineData(PaymentMethod.Pos, "POS-1234")]
    public void NonCashPaymentRequiresOperationCodeAndApprovesExactSaleTotal(PaymentMethod method, string operationCode)
    {
        var sale = CreateSale(method, operationCode: operationCode);

        Assert.Equal(80m, sale.TotalAmount);
        Assert.Equal(sale.TotalAmount, sale.Payment.Amount);
        Assert.Null(sale.Payment.AmountReceived);
        Assert.Equal(0m, sale.Payment.Change);
        Assert.Equal(operationCode, sale.Payment.OperationCode);
    }

    [Theory]
    [InlineData(PaymentMethod.YapePlin, "123")]
    [InlineData(PaymentMethod.Pos, "1234567890123456789012345678901")]
    [InlineData(PaymentMethod.YapePlin, null)]
    public void NonCashPaymentRejectsInvalidOperationCodes(PaymentMethod method, string? operationCode)
    {
        Assert.Throws<ArgumentException>(() => CreateSale(method, operationCode: operationCode));
    }

    [Fact]
    public void CashPaymentRejectsOperationCode()
    {
        Assert.Throws<ArgumentException>(() => CreateSale(PaymentMethod.Cash, 100m, "CASH-1234"));
    }

    [Fact]
    public void SaleRejectsInvalidSeatCountAndPrice()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Sale.Create(Guid.NewGuid(), "RA-V000001", Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 40m, 0, PaymentMethod.Cash,
            DateTimeOffset.UtcNow, 40m));
        Assert.Throws<ArgumentOutOfRangeException>(() => Sale.Create(Guid.NewGuid(), "RA-V000001", Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 0m, 1, PaymentMethod.Cash,
            DateTimeOffset.UtcNow, 40m));
    }

    private static Sale CreateSale(PaymentMethod method, decimal? amountReceived = null, string? operationCode = null) =>
        Sale.Create(Guid.NewGuid(), "RA-V000001", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), Guid.NewGuid(), 40m, 2, method, DateTimeOffset.UtcNow, amountReceived, operationCode);
}
