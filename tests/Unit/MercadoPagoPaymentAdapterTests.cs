using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Infrastructure.MercadoPago;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class MercadoPagoPaymentAdapterTests
{
    [Fact]
    public async Task CreatesDecimalPenOrderWithIdempotencyAndMapsApprovedIdentifiers()
    {
        HttpRequestMessage? sent = null;
        string? payload = null;
        using var client = Client(new FakeHandler(async (request, _) =>
        {
            sent = request;
            payload = await request.Content!.ReadAsStringAsync();
            return Json(HttpStatusCode.Created,
                """{"id":"ord_123","status":"processed","transactions":{"payments":[{"id":"pay_123","status":"processed","status_detail":"accredited"}]}}""");
        }));
        var adapter = Adapter(client);
        var command = new CreateChargeCommand(Guid.NewGuid(), Guid.NewGuid(), "brick_token", 125.50m,
            "passenger@example.test", "Compra de pasajes", "visa", 1, "DNI", "12345678");

        var result = await adapter.CreateChargeAsync(command);
        Assert.NotNull(sent);
        Assert.Equal(HttpMethod.Post, sent!.Method);
        Assert.Equal("https://api.mercadopago.com/v1/orders", sent.RequestUri!.ToString());
        Assert.Equal("Bearer", sent.Headers.Authorization!.Scheme);
        Assert.Equal("server-only-test-token", sent.Headers.Authorization.Parameter);
        Assert.StartsWith("online-payment-", sent.Headers.GetValues("X-Idempotency-Key").Single());
        Assert.Contains("\"total_amount\":\"125.50\"", payload!, StringComparison.Ordinal);
        Assert.Contains("\"amount\":\"125.50\"", payload!, StringComparison.Ordinal);
        Assert.Contains("\"token\":\"brick_token\"", payload!, StringComparison.Ordinal);
        Assert.Contains("\"number\":\"12345678\"", payload!, StringComparison.Ordinal);
        Assert.Equal("ord_123", result.OrderId);
        Assert.Equal("pay_123", result.PaymentId);
        Assert.Equal(PaymentProviderOutcome.Approved, result.Outcome);
        Assert.Equal(MercadoPagoPaymentAdapter.RequestTimeout, client.Timeout);
    }

    [Theory]
    [InlineData("processing", PaymentProviderOutcome.Pending)]
    [InlineData("failed", PaymentProviderOutcome.Rejected)]
    [InlineData("canceled", PaymentProviderOutcome.Error)]
    public async Task MapsProviderOrderStatuses(string status, PaymentProviderOutcome expected)
    {
        using var client = Client(new FakeHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK,
            $"{{\"id\":\"ord_x\",\"status\":\"{status}\",\"transactions\":{{\"payments\":[{{\"id\":\"pay_x\",\"status\":\"{status}\"}}]}}}}"))));
        var result = await Adapter(client).CreateChargeAsync(Command());
        Assert.Equal(expected, result.Outcome);
    }

    [Fact]
    public async Task GetsEscapedOrderAndReturnsNullForMissingOrder()
    {
        var paths = new List<string>();
        using var client = Client(new FakeHandler((request, _) =>
        {
            paths.Add(request.RequestUri!.PathAndQuery);
            return Task.FromResult(paths.Count == 1
                ? Json(HttpStatusCode.OK, """{"id":"ord/one","status":"processed","transactions":{"payments":[{"id":"pay_1","status":"processed"}]}}""")
                : Json(HttpStatusCode.NotFound, "{}"));
        }));
        var adapter = Adapter(client);
        var result = await adapter.GetOrderAsync("ord/one");
        var missing = await adapter.GetOrderAsync("ord_missing");
        Assert.Equal("/v1/orders/ord%2Fone", paths[0]);
        Assert.Equal("pay_1", result!.PaymentId);
        Assert.Null(missing);
    }

    [Fact]
    public async Task SearchesByLocalAttemptReferenceAndValidatesTheReturnedReference()
    {
        var paymentId = Guid.NewGuid();
        string? requestedPath = null;
        using var client = Client(new FakeHandler((request, _) =>
        {
            requestedPath = request.RequestUri!.PathAndQuery;
            var json = $"{{\"data\":[{{\"id\":\"ord_recovered\",\"external_reference\":\"{paymentId:D}\",\"status\":\"processing\",\"transactions\":{{\"payments\":[{{\"id\":\"pay_recovered\",\"status\":\"processing\"}}]}}}}]}}";
            return Task.FromResult(Json(HttpStatusCode.OK, json));
        }));

        var result = await Adapter(client).SearchOrderAsync(paymentId, DateTimeOffset.UtcNow.AddMinutes(-2));
        Assert.Contains("/v1/orders?begin_date=", requestedPath, StringComparison.Ordinal);
        Assert.Contains($"external_reference={Uri.EscapeDataString(paymentId.ToString("D"))}", requestedPath, StringComparison.Ordinal);
        Assert.Equal("ord_recovered", result!.OrderId);
        Assert.Equal("pay_recovered", result.PaymentId);
        Assert.Equal(PaymentProviderOutcome.Pending, result.Outcome);
    }

    [Fact]
    public async Task RefundsWholeOrderWithDistinctIdempotencyKeyAndDoesNotSendCardData()
    {
        HttpRequestMessage? sent = null;
        string? requestBody = null;
        using var client = Client(new FakeHandler((request, _) =>
        {
            sent = request;
            requestBody = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
            return Task.FromResult(Json(HttpStatusCode.OK, "{}"));
        }));
        var refund = new ProviderRefund(Guid.NewGuid(), "ord_refund", 88.00m, "solicitud_comprador");
        await Adapter(client).RefundAsync(refund);
        Assert.Equal("https://api.mercadopago.com/v1/orders/ord_refund/refund", sent!.RequestUri!.ToString());
        Assert.StartsWith("online-payment-", sent.Headers.GetValues("X-Idempotency-Key").Single());
        Assert.NotNull(sent.Content);
        Assert.Equal("{}", requestBody);
        Assert.DoesNotContain("card", requestBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ValidatesOrderFieldsAndRequiresAccessToken()
    {
        using var client = Client(new FakeHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK, "{}"))));
        await Assert.ThrowsAsync<ArgumentException>(() => Adapter(client).CreateChargeAsync(new CreateChargeCommand(
            Guid.NewGuid(), Guid.NewGuid(), "", 1m, "a@example.test", "test")));
        var unconfigured = new MercadoPagoPaymentAdapter(Client(new FakeHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK, "{}")))),
            Options.Create(new MercadoPagoPaymentOptions()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => unconfigured.GetOrderAsync("ord_1"));
    }

    private static MercadoPagoPaymentAdapter Adapter(HttpClient client) => new(client,
        Options.Create(new MercadoPagoPaymentOptions { AccessToken = "server-only-test-token" }));
    private static CreateChargeCommand Command() => new(Guid.NewGuid(), Guid.NewGuid(), "token", 10.00m,
        "a@example.test", "Compra");
    private static HttpClient Client(HttpMessageHandler handler) => new(handler) { BaseAddress = new Uri("https://api.mercadopago.com/") };
    private static HttpResponseMessage Json(HttpStatusCode status, string content) => new(status)
    { Content = new StringContent(content, Encoding.UTF8, "application/json") };
    private sealed class FakeHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    { protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request, cancellationToken); }
}
