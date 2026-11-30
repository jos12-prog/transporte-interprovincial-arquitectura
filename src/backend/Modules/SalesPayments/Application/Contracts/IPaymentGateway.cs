namespace TransportPlatform.Modules.SalesPayments.Application.Contracts;

public enum PaymentProviderOutcome
{
    Approved,
    Rejected,
    Error,
    RequiresThreeDs,
    Pending
}

public sealed record CreateChargeCommand(
    Guid PaymentId,
    Guid ReservationId,
    string Token,
    decimal Amount,
    string Email,
    string Description,
    string PaymentMethodId = "visa",
    int Installments = 1,
    string? IdentificationType = null,
    string? IdentificationNumber = null);

public sealed record ProviderCharge(string? OrderId, string? PaymentId, PaymentProviderOutcome Outcome, string? UserMessage = null);

public sealed record ProviderRefund(Guid PaymentId, string OrderId, decimal Amount, string Reason);

public interface IPaymentGateway
{
    Task<ProviderCharge> CreateChargeAsync(CreateChargeCommand command, CancellationToken cancellationToken = default);
    Task<ProviderCharge?> GetOrderAsync(string orderId, CancellationToken cancellationToken = default);
    Task<ProviderCharge?> SearchOrderAsync(Guid paymentId, DateTimeOffset createdAtUtc, CancellationToken cancellationToken = default);
    Task RefundAsync(ProviderRefund refund, CancellationToken cancellationToken = default);
}
