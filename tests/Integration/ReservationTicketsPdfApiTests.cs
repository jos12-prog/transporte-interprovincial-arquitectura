using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;
using TransportPlatform.Modules.CompaniesAgencies.Infrastructure.Persistence;
using TransportPlatform.Shared.Contracts.Trips;
using Xunit;
using Microsoft.EntityFrameworkCore;

namespace TransportPlatform.Integration.Tests;

[Collection(HostIntegrationCollection.Name)]
public sealed class ReservationTicketsPdfApiTests
{
    [Fact]
    public async Task OwnerDownloadsTicketsGroupedByPassengerWhileOthersAndUnknownKeysGetNotFound()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16")
            .WithDatabase("reservation_tickets_pdf").WithUsername("test").WithPassword("test-password").Build();
        await using var redis = new RedisBuilder().WithImage("redis:7").Build();
        await Task.WhenAll(postgres.StartAsync(), redis.StartAsync());
        var settings = new Dictionary<string, string?>
        {
            ["POSTGRES_CONNECTION_STRING"] = postgres.GetConnectionString(),
            ["POSTGRES_HOST"] = postgres.Hostname,
            ["POSTGRES_PORT"] = postgres.GetMappedPublicPort(5432).ToString(),
            ["REDIS_HOST"] = redis.Hostname,
            ["REDIS_PORT"] = redis.GetMappedPublicPort(6379).ToString(),
            ["RABBITMQ_HOST"] = "127.0.0.1",
            ["RABBITMQ_PORT"] = "1",
            ["PAYMENTS_PROVIDER"] = "Fake",
            ["MERCADOPAGO_PUBLIC_KEY"] = "APP_USR_test_integration"
        };
        await using var factory = new IntegrationWebApplicationFactory(settings);
        using var client = factory.CreateClient();

        var ownerToken = await RegisterPassengerAsync(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerToken);
        var trip = await FindSeedTripAsync(client, factory);
        using var mapResponse = await client.GetAsync($"/api/v1/trips/{trip.TripId}/seats");
        mapResponse.EnsureSuccessStatusCode();
        using var mapJson = JsonDocument.Parse(await mapResponse.Content.ReadAsStringAsync());
        var seatIds = mapJson.RootElement.GetProperty("seats").EnumerateArray()
            .Where(item => item.GetProperty("status").GetString() == "Available")
            .Take(3).Select(item => item.GetProperty("tripSeatId").GetGuid()).ToArray();
        Assert.Equal(3, seatIds.Length);

        using var hold = await client.PostAsJsonAsync("/api/v1/reservations/holds", new { tripId = trip.TripId, tripSeatIds = seatIds });
        Assert.Equal(HttpStatusCode.OK, hold.StatusCode);
        using var holdJson = JsonDocument.Parse(await hold.Content.ReadAsStringAsync());
        var reservationId = holdJson.RootElement.GetProperty("reservationId").GetGuid();

        var heldSeats = await GetReservationTicketsAsync(client, reservationId);
        Assert.Equal(3, heldSeats.Count);
        var passengers = new object[]
        {
            new { reservationSeatId = heldSeats[0].GetProperty("reservationSeatId").GetGuid(), documentType = "Ce",
                documentNumber = "x123456", firstNames = "[Prueba] Ana", lastNames = "Pasajera" },
            new { reservationSeatId = heldSeats[1].GetProperty("reservationSeatId").GetGuid(), documentType = "Ce",
                documentNumber = "X123456", firstNames = "[Prueba] Ana", lastNames = "Pasajera" },
            new { reservationSeatId = heldSeats[2].GetProperty("reservationSeatId").GetGuid(), documentType = "Dni",
                documentNumber = "87654321", firstNames = "[Prueba] Luis", lastNames = "Gómez" }
        };
        using (var update = await client.PutAsJsonAsync($"/api/v1/reservations/{reservationId}/passengers", new
        {
            contactPhone = "987654321",
            contactEmail = "tickets-pdf@example.test",
            whatsappConsent = false,
            passengers
        }))
            Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);

        // Before paying there are no issued tickets: the reservation yields no PDF.
        using (var unpaid = await client.GetAsync($"/api/v1/me/reservations/{reservationId}/tickets.pdf"))
            Assert.Equal(HttpStatusCode.NotFound, unpaid.StatusCode);

        using (var payment = await client.PostAsJsonAsync($"/api/v1/reservations/{reservationId}/payments",
                   new { clientRequestId = Guid.NewGuid(), token = "tkn_test_approve" }))
        {
            Assert.Equal(HttpStatusCode.OK, payment.StatusCode);
            using var paymentJson = JsonDocument.Parse(await payment.Content.ReadAsStringAsync());
            Assert.Equal("Approved", paymentJson.RootElement.GetProperty("status").GetString());
        }

        var tickets = await GetReservationTicketsAsync(client, reservationId);
        var keys = tickets.Select(item => item.GetProperty("passengerKey").GetString()!).ToArray();
        Assert.Equal(keys[0], keys[1]);
        Assert.NotEqual(keys[0], keys[2]);
        Assert.All(keys, key => Assert.Matches("^[0-9a-f]{32}$", key));
        Assert.DoesNotContain("123456", keys[0]);

        var url = $"/api/v1/me/reservations/{reservationId}/tickets.pdf";
        using (var all = await client.GetAsync(url))
        {
            Assert.Equal(HttpStatusCode.OK, all.StatusCode);
            Assert.Equal("application/pdf", all.Content.Headers.ContentType?.MediaType);
            var bytes = await all.Content.ReadAsByteArrayAsync();
            Assert.StartsWith("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
            Assert.Equal(2, CountPages(bytes));
            Assert.DoesNotContain("X123456", Encoding.Latin1.GetString(bytes), StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("87654321", Encoding.Latin1.GetString(bytes));
            var fileName = all.Content.Headers.ContentDisposition?.FileNameStar ?? all.Content.Headers.ContentDisposition?.FileName;
            Assert.Matches(@"^""?RA-V\d+\.pdf""?$", fileName);
        }

        using (var single = await client.GetAsync($"{url}?passenger={keys[2]}"))
        {
            Assert.Equal(HttpStatusCode.OK, single.StatusCode);
            Assert.Equal("application/pdf", single.Content.Headers.ContentType?.MediaType);
            Assert.Equal(1, CountPages(await single.Content.ReadAsByteArrayAsync()));
            var fileName = single.Content.Headers.ContentDisposition?.FileNameStar ?? single.Content.Headers.ContentDisposition?.FileName;
            Assert.Matches(@"^""?RA-V\d+-prueba-luis-gomez\.pdf""?$", fileName);
        }
        using (var grouped = await client.GetAsync($"{url}?passenger={keys[0]}"))
        {
            Assert.Equal(HttpStatusCode.OK, grouped.StatusCode);
            Assert.Equal(1, CountPages(await grouped.Content.ReadAsByteArrayAsync()));
        }

        foreach (var invalid in new[] { "ffffffffffffffffffffffffffffffff", "no-es-una-clave", "ABC" })
        {
            using var response = await client.GetAsync($"{url}?passenger={invalid}");
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        }
        using (var unknownReservation = await client.GetAsync($"/api/v1/me/reservations/{Guid.NewGuid()}/tickets.pdf"))
            Assert.Equal(HttpStatusCode.NotFound, unknownReservation.StatusCode);

        using (var anonymous = factory.CreateClient())
        using (var response = await anonymous.GetAsync(url))
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        var otherToken = await RegisterPassengerAsync(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", otherToken);
        foreach (var path in new[] { url, $"{url}?passenger={keys[0]}" })
        {
            using var foreign = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
            Assert.Equal("application/problem+json", foreign.Content.Headers.ContentType?.MediaType);
        }
    }

    private static int CountPages(byte[] pdf) =>
        Regex.Matches(Encoding.Latin1.GetString(pdf), @"/Type\s*/Page\b").Count;

    private static async Task<List<JsonElement>> GetReservationTicketsAsync(HttpClient client, Guid reservationId)
    {
        using var response = await client.GetAsync("/api/v1/me/reservations");
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.EnumerateArray()
            .Single(item => item.GetProperty("reservationId").GetGuid() == reservationId)
            .GetProperty("tickets").EnumerateArray().Select(item => item.Clone()).ToList();
    }

    private static async Task<string> RegisterPassengerAsync(HttpClient client)
    {
        var email = $"tickets-pdf-{Guid.NewGuid():N}@example.test";
        using var register = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            firstNames = "Pasajero PDF",
            lastNames = "Integration",
            documentType = "Dni",
            documentNumber = RandomNumberGenerator.GetInt32(10_000_000, 99_999_999).ToString(),
            email,
            phoneNumber = "999111222",
            password = "Integration-passenger-password",
            termsAccepted = true,
            whatsappConsent = false
        });
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            identifier = email,
            password = "Integration-passenger-password"
        });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var payload = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        return payload.RootElement.GetProperty("accessToken").GetString()!;
    }

    private static async Task<ScheduledTripSummary> FindSeedTripAsync(HttpClient client,
        IntegrationWebApplicationFactory factory)
    {
        Guid companyId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            companyId = await scope.ServiceProvider.GetRequiredService<CompaniesAgenciesDbContext>()
                .Companies.Where(item => item.Name == "Andes Express").Select(item => item.Id).SingleAsync();
        }
        var date = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-5)).DateTime).AddDays(1);
        var path = $"/api/v1/trips/search?origin=Ayacucho&destination=Lima&date={date:yyyy-MM-dd}&companyId={companyId}&departureFrom=06%3A00&departureTo=06%3A00";
        using var response = await client.GetAsync(path);
        response.EnsureSuccessStatusCode();
        var trips = await response.Content.ReadFromJsonAsync<ScheduledTripSummary[]>();
        return Assert.Single(trips!);
    }
}
