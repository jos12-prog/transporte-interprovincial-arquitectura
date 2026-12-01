using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence;
using TransportPlatform.Modules.TransportScheduling.Domain.Entities;
using TransportPlatform.Modules.TransportScheduling.Infrastructure.Persistence;
using Xunit;

namespace TransportPlatform.Integration.Tests;

[Collection(HostIntegrationCollection.Name)]
public sealed class CounterSalesWorkflowApiTests
{
    [Fact]
    public async Task CounterSaleCoordinatesHoldsConcurrencyIdempotencyPdfScopeAndCancellation()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16")
            .WithDatabase("counter_sales_workflow").WithUsername("test").WithPassword("test-password").Build();
        await postgres.StartAsync();
        using var factory = new IntegrationWebApplicationFactory(new Dictionary<string, string?>
        {
            ["POSTGRES_CONNECTION_STRING"] = postgres.GetConnectionString(),
            ["POSTGRES_HOST"] = postgres.Hostname,
            ["POSTGRES_PORT"] = postgres.GetMappedPublicPort(5432).ToString(),
            ["RABBITMQ_HOST"] = "127.0.0.1",
            ["RABBITMQ_PORT"] = "1"
        });
        using var client = factory.CreateClient();

        var agentToken = await LoginAsync(client, "agente@andesexpress.test", "Integration-agent-password");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", agentToken);
        var adminToken = await LoginAsync(client, "admin.agencia@andesexpress.test", "Integration-agencyadmin-password");
        using var agencyResponse = await client.GetAsync("/api/v1/staff/agencies");
        agencyResponse.EnsureSuccessStatusCode();
        using var agencyJson = JsonDocument.Parse(await agencyResponse.Content.ReadAsStringAsync());
        var agencyId = agencyJson.RootElement[0].GetProperty("agencyId").GetGuid();
        var adminAgencyId = agencyJson.RootElement[0].GetProperty("agencyId").GetGuid();
        var departures = await FindDepartureAsync(client, agencyId);
        Assert.Equal("Ayacucho", departures.Origin);
        var seatMap = await client.GetFromJsonAsync<SeatMapDto>($"/api/v1/trips/{departures.TripId}/seats");
        Assert.NotNull(seatMap);
        Assert.DoesNotContain("passenger", JsonSerializer.Serialize(seatMap), StringComparison.OrdinalIgnoreCase);
        var available = seatMap.Seats.Where(seat => seat.Status == "Available").ToArray();
        Assert.True(available.Length >= 3);
        var passengerToken = await RegisterPassengerAsync(client);

        // Una retención digital mantiene el asiento fuera de venta hasta que su titular la libere.
        using var holdRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/reservations/holds")
        {
            Content = JsonContent.Create(new { tripId = departures.TripId, tripSeatIds = new[] { available[0].TripSeatId } })
        };
        holdRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", passengerToken);
        using var holdResponse = await client.SendAsync(holdRequest);
        holdResponse.EnsureSuccessStatusCode();
        using var holdJson = JsonDocument.Parse(await holdResponse.Content.ReadAsStringAsync());
        var holdId = holdJson.RootElement.GetProperty("reservationId").GetGuid();
        var holdToken = holdJson.RootElement.GetProperty("holdToken").GetString()!;
        var heldSale = SalePayload(departures.TripId, available[0].TripSeatId, departures.Price);
        using var heldConflict = await client.PostAsJsonAsync($"/api/v1/staff/agencies/{agencyId}/counter-sales", heldSale);
        Assert.Equal(HttpStatusCode.Conflict, heldConflict.StatusCode);
        await AssertProblemAsync(heldConflict, HttpStatusCode.Conflict);
        using var releaseRequest = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/reservations/holds/{holdId}");
        releaseRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", passengerToken);
        releaseRequest.Headers.Add("X-Hold-Token", holdToken);
        using var release = await client.SendAsync(releaseRequest);
        Assert.Equal(HttpStatusCode.NoContent, release.StatusCode);

        // Dos agentes virtuales intentan el mismo asiento; el lock y el índice dejan una sola venta.
        var competingPayloads = new[]
        {
            SalePayload(departures.TripId, available[1].TripSeatId, departures.Price),
            SalePayload(departures.TripId, available[1].TripSeatId, departures.Price)
        };
        var competing = await Task.WhenAll(competingPayloads.Select(payload => client.PostAsJsonAsync(
            $"/api/v1/staff/agencies/{agencyId}/counter-sales", payload)));
        try
        {
            Assert.Single(competing, response => response.StatusCode == HttpStatusCode.Created);
            var winnerResponse = Assert.Single(competing, response => response.StatusCode == HttpStatusCode.Created);
            var conflictResponse = Assert.Single(competing, response => response.StatusCode == HttpStatusCode.Conflict);
            await AssertProblemAsync(conflictResponse, HttpStatusCode.Conflict);
            using var saleJson = JsonDocument.Parse(await winnerResponse.Content.ReadAsStringAsync());
            var saleId = saleJson.RootElement.GetProperty("saleId").GetGuid();
            var saleCode = saleJson.RootElement.GetProperty("saleCode").GetString();
            Assert.Equal("Issued", saleJson.RootElement.GetProperty("tickets")[0].GetProperty("status").GetString());

            // Reintentar con el clientRequestId ganador devuelve el mismo recurso sin duplicar.
            var winnerPayload = competingPayloads[Array.IndexOf(competing, winnerResponse)];
            using var winnerPayloadJson = JsonDocument.Parse(JsonSerializer.Serialize(winnerPayload));
            var winnerDni = winnerPayloadJson.RootElement.GetProperty("passengers")[0].GetProperty("dni").GetString()!;
            var winnerFirstNames = winnerPayloadJson.RootElement.GetProperty("passengers")[0].GetProperty("firstNames").GetString()!;
            using var retry = await client.PostAsJsonAsync($"/api/v1/staff/agencies/{agencyId}/counter-sales", winnerPayload);
            Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
            using var retryJson = JsonDocument.Parse(await retry.Content.ReadAsStringAsync());
            Assert.Equal(saleId, retryJson.RootElement.GetProperty("saleId").GetGuid());

            using var detail = await client.GetAsync($"/api/v1/staff/agencies/{agencyId}/counter-sales/{saleId}");
            Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
            using var pdf = await client.GetAsync($"/api/v1/staff/agencies/{agencyId}/counter-sales/{saleId}/tickets.pdf");
            Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
            var pdfBytes = await pdf.Content.ReadAsByteArrayAsync();
            Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(pdfBytes, 0, 4));

            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
            using var otherAgentSale = await client.GetAsync($"/api/v1/staff/agencies/{agencyId}/counter-sales/{saleId}");
            Assert.Equal(HttpStatusCode.NotFound, otherAgentSale.StatusCode);
            await AssertProblemAsync(otherAgentSale, HttpStatusCode.NotFound);
            using var otherAgentPdf = await client.GetAsync($"/api/v1/staff/agencies/{agencyId}/counter-sales/{saleId}/tickets.pdf");
            Assert.Equal(HttpStatusCode.NotFound, otherAgentPdf.StatusCode);
            await AssertProblemAsync(otherAgentPdf, HttpStatusCode.NotFound);

            using var cancelSaleTrip = await client.PostAsync($"/api/v1/admin/agencies/{adminAgencyId}/trips/{departures.TripId}/cancel", null);
            Assert.Equal(HttpStatusCode.Conflict, cancelSaleTrip.StatusCode);

            await using var salesScope = factory.Services.CreateAsyncScope();
            var salesDb = salesScope.ServiceProvider.GetRequiredService<SalesPaymentsDbContext>();
            // payload es jsonb: PostgreSQL no admite LIKE sobre jsonb, por eso se filtra en memoria.
            var payloads = await salesDb.OutboxMessages.AsNoTracking()
                .Where(item => item.EventType == "CounterSaleCompleted")
                .Select(item => item.Payload).ToListAsync();
            var eventPayload = Assert.Single(payloads, payload => payload.Contains(saleId.ToString(), StringComparison.Ordinal));
            Assert.DoesNotContain(winnerDni, eventPayload, StringComparison.Ordinal);
            Assert.DoesNotContain(winnerFirstNames, eventPayload, StringComparison.Ordinal);
            Assert.Contains(saleCode!, eventPayload, StringComparison.Ordinal);

            var noConsentEvents = await salesDb.OutboxMessages.AsNoTracking()
                .Where(item => item.EventType == "CounterSaleWhatsappRequested")
                .Select(item => item.Payload).ToListAsync();
            Assert.DoesNotContain(noConsentEvents, payload => payload.Contains(saleCode!, StringComparison.Ordinal));

            using var consentedResponse = await client.PostAsJsonAsync($"/api/v1/staff/agencies/{agencyId}/counter-sales",
                SalePayload(departures.TripId, available[2].TripSeatId, departures.Price, true));
            Assert.Equal(HttpStatusCode.Created, consentedResponse.StatusCode);
            using var consentedJson = JsonDocument.Parse(await consentedResponse.Content.ReadAsStringAsync());
            var consentedSaleCode = consentedJson.RootElement.GetProperty("saleCode").GetString()!;
            var whatsappPayloads = await salesDb.OutboxMessages.AsNoTracking()
                .Where(item => item.EventType == "CounterSaleWhatsappRequested")
                .Select(item => item.Payload).ToListAsync();
            var whatsappPayload = Assert.Single(whatsappPayloads, payload => payload.Contains(consentedSaleCode, StringComparison.Ordinal));
            using var whatsappJson = JsonDocument.Parse(whatsappPayload);
            var notification = whatsappJson.RootElement.GetProperty("notification");
            Assert.True(notification.GetProperty("WhatsappConsent").GetBoolean());
            Assert.Equal(departures.Origin, notification.GetProperty("Origin").GetString());
            Assert.Equal("987654321", notification.GetProperty("ContactPhone").GetString());
            Assert.DoesNotContain("[Prueba] Counter", whatsappPayload, StringComparison.Ordinal);
        }
        finally
        {
            foreach (var response in competing) response.Dispose();
        }

        // Viaje cancelado y viaje partido no aceptan una venta.
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var secondDeparture = await FindDepartureAsync(client, agencyId, excludedTripId: departures.TripId);
        // El mapa público responde 404 para viajes cancelados o partidos: se lee antes de cambiar su estado.
        var cancelledMap = await client.GetFromJsonAsync<SeatMapDto>($"/api/v1/trips/{secondDeparture.TripId}/seats");
        using var cancelSecond = await client.PostAsync($"/api/v1/admin/agencies/{agencyId}/trips/{secondDeparture.TripId}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancelSecond.StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", agentToken);
        using var cancelledSale = await client.PostAsJsonAsync($"/api/v1/staff/agencies/{agencyId}/counter-sales",
            SalePayload(secondDeparture.TripId, cancelledMap!.Seats[0].TripSeatId, secondDeparture.Price));
        Assert.Equal(HttpStatusCode.Conflict, cancelledSale.StatusCode);

        var thirdDeparture = await FindDepartureAsync(client, agencyId, excludedTripId: departures.TripId, secondDeparture.TripId);
        var thirdMap = await client.GetFromJsonAsync<SeatMapDto>($"/api/v1/trips/{thirdDeparture.TripId}/seats");
        await using (var schedulingScope = factory.Services.CreateAsyncScope())
        {
            var schedulingDb = schedulingScope.ServiceProvider.GetRequiredService<TransportSchedulingDbContext>();
            var trip = await schedulingDb.Trips.SingleAsync(item => item.Id == thirdDeparture.TripId);
            typeof(Trip).GetProperty(nameof(Trip.DepartureAtUtc))!.SetValue(trip, DateTimeOffset.UtcNow.AddMinutes(-1));
            await schedulingDb.SaveChangesAsync();
        }
        using var departedSale = await client.PostAsJsonAsync($"/api/v1/staff/agencies/{agencyId}/counter-sales",
            SalePayload(thirdDeparture.TripId, thirdMap!.Seats[0].TripSeatId, thirdDeparture.Price));
        Assert.Equal(HttpStatusCode.Conflict, departedSale.StatusCode);
        await AssertProblemAsync(departedSale, HttpStatusCode.Conflict);
    }

    private static async Task<DepartureDto> FindDepartureAsync(HttpClient client, Guid agencyId, Guid excludedTripId = default, Guid excludedTripId2 = default)
    {
        var limaDate = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-5)).DateTime);
        for (var day = 0; day < 7; day++)
        {
            using var response = await client.GetAsync($"/api/v1/staff/agencies/{agencyId}/departures?date={limaDate.AddDays(day):yyyy-MM-dd}");
            if (!response.IsSuccessStatusCode) continue;
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            foreach (var item in document.RootElement.GetProperty("departures").EnumerateArray())
            {
                var tripId = item.GetProperty("tripId").GetGuid();
                if (tripId == excludedTripId || tripId == excludedTripId2 || item.GetProperty("isCancelled").GetBoolean() ||
                    item.GetProperty("availableSeats").GetInt32() < 1 || DateTimeOffset.Parse(item.GetProperty("departureAtUtc").GetString()!) <= DateTimeOffset.UtcNow)
                    continue;
                return new DepartureDto(tripId, item.GetProperty("origin").GetString()!, item.GetProperty("price").GetDecimal());
            }
        }
        throw new InvalidOperationException("The development seed must include at least three upcoming Andes Express departures.");
    }

    private static object SalePayload(Guid tripId, Guid seatId, decimal price, bool? whatsappConsent = null)
    {
        var payload = new Dictionary<string, object?>
        {
            ["clientRequestId"] = Guid.NewGuid(),
            ["tripId"] = tripId,
            ["tripSeatIds"] = new[] { seatId },
            ["passengers"] = new[] { new { dni = Random.Shared.Next(10_000_000, 99_999_999).ToString(), firstNames = "[Prueba] Pasajero", lastNames = "[Prueba] Counter", phone = "987654321" } },
            ["paymentMethod"] = "Cash",
            ["amountReceived"] = price,
            ["operationCode"] = null
        };
        if (whatsappConsent.HasValue)
            payload["whatsappConsent"] = whatsappConsent.Value;
        return payload;
    }

    private static async Task<string> LoginAsync(HttpClient client, string identifier, string password)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { identifier, password });
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("accessToken").GetString()!;
    }

    private static async Task<string> RegisterPassengerAsync(HttpClient client)
    {
        var unique = Guid.NewGuid().ToString("N");
        var registration = new
        {
            firstNames = "Pasajero de prueba",
            lastNames = "Counter Sales",
            documentType = "Dni",
            documentNumber = Random.Shared.Next(10_000_000, 99_999_999).ToString(),
            email = $"counter-passenger-{unique}@example.test",
            phoneNumber = "999111222",
            password = "Integration-passenger-password",
            termsAccepted = true,
            whatsappConsent = false
        };
        using var registered = await client.PostAsJsonAsync("/api/v1/auth/register", registration);
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        return await LoginAsync(client, registration.email, registration.password);
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal((int)status, document.RootElement.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(document.RootElement.GetProperty("title").GetString()));
    }

    private sealed record DepartureDto(Guid TripId, string Origin, decimal Price);
    private sealed record SeatMapDto(Guid TripId, SeatDto[] Seats);
    private sealed record SeatDto(Guid TripSeatId, int Number, string Status);
}
