using System.Collections.Concurrent;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;

namespace TransportPlatform.Modules.SalesPayments.Infrastructure.MercadoPago;

public sealed class FakePaymentGateway : IPaymentGateway
{
    public const string ApproveToken = "tkn_test_approve";
    public const string DeclineToken = "tkn_test_decline";
    public const string ErrorToken = "tkn_test_error";
    private readonly ConcurrentDictionary<string, ProviderCharge> _orders = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, byte> _refundedOrders = new(StringComparer.Ordinal);

    public Task<ProviderCharge> CreateChargeAsync(CreateChargeCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.PaymentId == Guid.Empty || command.ReservationId == Guid.Empty || command.Amount <= 0 ||
            decimal.Round(command.Amount, 2) != command.Amount || string.IsNullOrWhiteSpace(command.Token) || string.IsNullOrWhiteSpace(command.Email))
            throw new ArgumentException("Payment, reservation, token, email and a positive amount are required.", nameof(command));

        var orderId = $"ord_test_{command.PaymentId:N}";
        var paymentId = $"pay_test_{command.PaymentId:N}";
        var result = command.Token.Trim() switch
        {
            ApproveToken => new ProviderCharge(orderId, paymentId, PaymentProviderOutcome.Approved, "Pago aprobado."),
            DeclineToken => new ProviderCharge(orderId, paymentId, PaymentProviderOutcome.Rejected, "La tarjeta fue rechazada."),
            ErrorToken => new ProviderCharge(null, null, PaymentProviderOutcome.Error, "No se pudo completar el pago de prueba."),
            _ => new ProviderCharge(null, null, PaymentProviderOutcome.Rejected, "Token Fake no reconocido.")
        };
        if (result.OrderId is not null) _orders[result.OrderId] = result;
        return Task.FromResult(result);
    }

    public Task<ProviderCharge?> GetOrderAsync(string orderId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(orderId)) throw new ArgumentException("An order identifier is required.", nameof(orderId));
        _orders.TryGetValue(orderId.Trim(), out var order);
        return Task.FromResult(order);
    }

    public Task<ProviderCharge?> SearchOrderAsync(Guid paymentId, DateTimeOffset createdAtUtc,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(_orders.Values.SingleOrDefault(order => order.OrderId == $"ord_test_{paymentId:N}"));

    public Task RefundAsync(ProviderRefund refund, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(refund);
        if (refund.PaymentId == Guid.Empty || refund.Amount <= 0 || string.IsNullOrWhiteSpace(refund.OrderId) ||
            !_orders.ContainsKey(refund.OrderId.Trim()))
            throw new InvalidOperationException("The Fake payment order cannot be refunded.");
        _refundedOrders.TryAdd(refund.OrderId.Trim(), 0);
        return Task.CompletedTask;
    }

    public bool WasRefunded(string orderId) => _refundedOrders.ContainsKey(orderId);
}
