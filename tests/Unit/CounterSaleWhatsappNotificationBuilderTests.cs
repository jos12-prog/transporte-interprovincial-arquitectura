using System.Text.Json;
using TransportPlatform.Host;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class CounterSaleWhatsappNotificationBuilderTests
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 1, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public void GroupsPassengersByNormalizedPhoneAndSortsSeatNumbers()
    {
        var messages = Build(true,
        [
            new CounterSaleWhatsappCandidate(12, "Ana María", "987 654 321"),
            new CounterSaleWhatsappCandidate(4, "Luis", "987654321")
        ]);

        var message = Assert.Single(messages);
        Assert.Equal("CounterSaleWhatsappRequested", message.EventType);
        using var payload = JsonDocument.Parse(message.Payload);
        Assert.Equal("RA-V000001", payload.RootElement.GetProperty("saleCode").GetString());
        var notification = payload.RootElement.GetProperty("notification");
        Assert.True(notification.GetProperty("WhatsappConsent").GetBoolean());
        Assert.Equal("987654321", notification.GetProperty("ContactPhone").GetString());
        Assert.Equal("Ana", notification.GetProperty("PassengerFirstName").GetString());
        Assert.Equal(new[] { 4, 12 }, notification.GetProperty("SeatNumbers").EnumerateArray().Select(item => item.GetInt32()));
        Assert.DoesNotContain("Dni", message.Payload, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("LastNames", message.Payload, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CreatesOneMessagePerDistinctNormalizedPhone()
    {
        var messages = Build(true,
        [
            new CounterSaleWhatsappCandidate(1, "Ana", "987654321"),
            new CounterSaleWhatsappCandidate(2, "Luis", "912345678")
        ]);

        Assert.Equal(2, messages.Count);
        Assert.All(messages, message => Assert.Equal("CounterSaleWhatsappRequested", message.EventType));
    }

    [Fact]
    public void CreatesNoMessageWithoutConsent()
    {
        var messages = Build(false, [new CounterSaleWhatsappCandidate(1, "Ana", "987654321")]);

        Assert.Empty(messages);
    }

    private static IReadOnlyList<TransportPlatform.Modules.SalesPayments.Domain.Entities.OutboxMessage> Build(
        bool consent, IReadOnlyList<CounterSaleWhatsappCandidate> passengers) =>
        CounterSaleWhatsappNotificationBuilder.Build(consent, "RA-V000001", CreatedAt, "Ayacucho", "Huanta",
            CreatedAt.AddHours(2), passengers);
}
