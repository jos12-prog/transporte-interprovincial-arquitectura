using TransportPlatform.Modules.SalesPayments.Domain.Entities;

namespace TransportPlatform.Modules.SalesPayments.Application.Contracts;

public sealed record OnlinePaymentResult(Guid PaymentId, string Status, string? UserMessage = null);

public interface IOnlinePaymentApprovalCoordinator
{
    Task CompleteApprovedPaymentAsync(Payment payment, CancellationToken cancellationToken = default);
}

public sealed class OnlinePaymentValidationException(string message) : Exception(message);
public sealed class OnlinePaymentNotFoundException(string message) : Exception(message);
public sealed class OnlinePaymentConflictException(string message) : Exception(message);
