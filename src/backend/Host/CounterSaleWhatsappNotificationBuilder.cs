using System.Text.Json;
using TransportPlatform.Modules.SalesPayments.Domain.Entities;

namespace TransportPlatform.Host;

public sealed record CounterSaleWhatsappCandidate(int SeatNumber, string FirstNames, string Phone);

public static class CounterSaleWhatsappNotificationBuilder
{
    public static IReadOnlyList<OutboxMessage> Build(
        bool whatsappConsent,
        string saleCode,
        DateTimeOffset consentAtUtc,
        string origin,
        string destination,
        DateTimeOffset departureAtUtc,
        IEnumerable<CounterSaleWhatsappCandidate> passengers)
    {
        ArgumentNullException.ThrowIfNull(passengers);
        if (!whatsappConsent)
            return [];

        var groups = passengers
            .Select(passenger => new
            {
                Passenger = passenger,
                Phone = NormalizePhone(passenger.Phone)
            })
            .GroupBy(item => item.Phone, StringComparer.Ordinal);

        return groups.Select(group =>
        {
            var first = group.First().Passenger;
            var firstName = first.FirstNames.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;
            var payload = JsonSerializer.Serialize(new
            {
                saleCode,
                notification = new
                {
                    WhatsappConsent = true,
                    WhatsappConsentAtUtc = consentAtUtc.ToUniversalTime(),
                    PassengerFirstName = firstName,
                    ContactPhone = group.Key,
                    Origin = origin,
                    Destination = destination,
                    DepartureAtUtc = departureAtUtc.ToUniversalTime(),
                    SeatNumbers = group.Select(item => item.Passenger.SeatNumber).Order().ToArray()
                }
            });

            return new OutboxMessage(Guid.NewGuid(), "CounterSaleWhatsappRequested", payload, consentAtUtc);
        }).ToArray();
    }

    private static string NormalizePhone(string phone) => new(phone.Where(char.IsDigit).ToArray());
}
