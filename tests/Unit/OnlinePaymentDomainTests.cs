using TransportPlatform.Modules.SalesPayments.Domain.Entities;
using TransportPlatform.Modules.SalesPayments.Domain.Enums;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class OnlinePaymentDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void OnlineAttemptUsesCardAndMovesThroughApprovedToRefundedOnce()
    {
        var reservationId = Guid.NewGuid();
        var passengerId = Guid.NewGuid();
        var requestId = Guid.NewGuid();
        var payment = Payment.CreateOnlineAttempt(reservationId, passengerId, requestId, 125.50m, Now);

        Assert.Equal(PaymentStatus.Pending, payment.Status);
        Assert.Equal(PaymentMethod.Card, payment.Method);
        Assert.Equal(125.50m, payment.Amount);
        Assert.Equal(reservationId, payment.ReservationId);
        Assert.Equal(passengerId, payment.PassengerUserId);
        Assert.Equal(requestId, payment.ClientRequestId);

        payment.Approve("ord_123", "pay_123", Now.AddSeconds(1));
        Assert.Equal(PaymentStatus.Approved, payment.Status);
        Assert.Equal("ord_123", payment.ProviderOrderId);
        Assert.Equal("pay_123", payment.ProviderPaymentId);
        payment.Approve("ord_123", "pay_123", Now.AddSeconds(2));
        Assert.Throws<InvalidOperationException>(() => payment.Approve("ord_other", "pay_other", Now.AddSeconds(2)));

        payment.Refund("ord_123", Now.AddMinutes(1));
        Assert.Equal(PaymentStatus.Refunded, payment.Status);
        Assert.Throws<InvalidOperationException>(() => payment.Refund("ord_123", Now.AddMinutes(2)));
    }

    [Fact]
    public async Task OnlineAttemptRepositoryIsIdempotentAndAllowsOnlyOneConcurrentPendingAttemptPerReservation()
    {
        var repository = new AtomicOnlinePaymentAttemptRepository();
        var reservationId = Guid.NewGuid();
        var passengerId = Guid.NewGuid();
        var attempts = Enumerable.Range(0, 32)
            .Select(_ => Payment.CreateOnlineAttempt(reservationId, passengerId, Guid.NewGuid(), 20m, Now))
            .ToArray();

        var results = await Task.WhenAll(attempts.Select(payment => repository.TryCreatePendingAsync(payment)));
        Assert.Single(results, created => created);

        var stored = Assert.IsType<Payment>(await repository.FindPendingForReservationAsync(reservationId));
        var retry = await repository.FindByRequestAsync(passengerId, reservationId, stored.ClientRequestId!.Value);
        Assert.Same(stored, retry);

        var sameRequestRetry = Payment.CreateOnlineAttempt(reservationId, passengerId, stored.ClientRequestId.Value, 20m, Now);
        Assert.False(await repository.TryCreatePendingAsync(sameRequestRetry));
        Assert.Same(stored, await repository.FindByRequestAsync(passengerId, reservationId, stored.ClientRequestId.Value));
    }

    [Fact]
    public void RepeatedProviderResultsAreIdempotentAndConflictingResultsAreRejected()
    {
        var approved = Payment.CreateOnlineAttempt(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 10m, Now);
        approved.Approve(" ord_approved ", " pay_approved ", Now);
        approved.Approve("ord_approved", "pay_approved", Now.AddMinutes(1));
        Assert.Equal(PaymentStatus.Approved, approved.Status);
        Assert.Equal("pay_approved", approved.ProviderPaymentId);
        Assert.Throws<InvalidOperationException>(() => approved.Approve("ord_other", "pay_other", Now));

        var rejected = Payment.CreateOnlineAttempt(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 10m, Now);
        rejected.Reject("ord_rejected", "pay_rejected", "Tarjeta rechazada");
        rejected.Reject("ord_rejected", "pay_rejected", "Otro mensaje duplicado");
        Assert.Equal(PaymentStatus.Rejected, rejected.Status);
        Assert.Throws<InvalidOperationException>(() => rejected.MarkError("ord_rejected", "pay_rejected", "Error"));
    }

    [Theory]
    [InlineData(PaymentStatus.Rejected)]
    [InlineData(PaymentStatus.Error)]
    public void RejectedAndErroredAttemptsCannotBeAppliedTwice(PaymentStatus outcome)
    {
        var payment = Payment.CreateOnlineAttempt(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 10m, Now);

        if (outcome == PaymentStatus.Rejected) payment.Reject("ord_decline", "pay_decline", "Tarjeta rechazada");
        else payment.MarkError("ord_error", "pay_error", "No se pudo completar el pago");

        Assert.Equal(outcome, payment.Status);
        Assert.Throws<InvalidOperationException>(() => payment.MarkError(null, null, "reintento"));
    }

    [Fact]
    public void AmountMustBePositiveWithTwoDecimalPlaces()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Payment.CreateOnlineAttempt(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 0m, Now));
        Assert.Throws<ArgumentOutOfRangeException>(() => Payment.CreateOnlineAttempt(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1.001m, Now));
    }

    [Fact]
    public void DigitalSaleRequiresApprovedPaymentForSamePassengerAndReservation()
    {
        var reservationId = Guid.NewGuid();
        var passengerId = Guid.NewGuid();
        var payment = Payment.CreateOnlineAttempt(reservationId, passengerId, Guid.NewGuid(), 80m, Now);
        payment.Approve("ord_sale", "pay_sale", Now);

        var sale = Sale.CreateDigital(Guid.NewGuid(), "RA-V000001", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            passengerId, reservationId, Guid.NewGuid(), 40m, 2, payment, Now);

        Assert.Equal(SaleChannel.Digital, sale.Channel);
        Assert.Null(sale.AgentUserId);
        Assert.Equal(passengerId, sale.PassengerUserId);
        Assert.Equal(sale.Id, payment.SaleId);
    }

    private sealed class AtomicOnlinePaymentAttemptRepository : IOnlinePaymentAttemptRepository
    {
        private readonly object _gate = new();
        private readonly List<Payment> _payments = [];

        public Task<Payment?> FindByIdAsync(Guid paymentId, CancellationToken cancellationToken = default)
        {
            lock (_gate) return Task.FromResult(_payments.FirstOrDefault(payment => payment.Id == paymentId));
        }

        public Task<Payment?> FindByProviderOrderIdAsync(string orderId, CancellationToken cancellationToken = default)
        {
            lock (_gate) return Task.FromResult(_payments.FirstOrDefault(payment => payment.ProviderOrderId == orderId));
        }

        public Task<Payment?> FindByProviderPaymentIdAsync(string paymentId, CancellationToken cancellationToken = default)
        {
            lock (_gate) return Task.FromResult(_payments.FirstOrDefault(payment => payment.ProviderPaymentId == paymentId));
        }

        public Task<Payment?> FindByRequestAsync(Guid passengerUserId, Guid reservationId, Guid clientRequestId,
            CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                return Task.FromResult(_payments.FirstOrDefault(payment => payment.PassengerUserId == passengerUserId &&
                    payment.ReservationId == reservationId && payment.ClientRequestId == clientRequestId));
            }
        }

        public Task<Payment?> FindPendingForReservationAsync(Guid reservationId, CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                return Task.FromResult(_payments.FirstOrDefault(payment => payment.ReservationId == reservationId &&
                    payment.Status == PaymentStatus.Pending));
            }
        }

        public Task<bool> TryCreatePendingAsync(Payment payment, CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                if (_payments.Any(existing => existing.PassengerUserId == payment.PassengerUserId &&
                    existing.ReservationId == payment.ReservationId && existing.ClientRequestId == payment.ClientRequestId) ||
                    _payments.Any(existing => existing.ReservationId == payment.ReservationId && existing.Status == PaymentStatus.Pending))
                {
                    return Task.FromResult(false);
                }

                _payments.Add(payment);
                return Task.FromResult(true);
            }
        }

        public Task UpdateAsync(Payment payment, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
