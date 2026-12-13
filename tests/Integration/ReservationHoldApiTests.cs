using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;
using TransportPlatform.Modules.CompaniesAgencies.Infrastructure.Persistence;
using TransportPlatform.Modules.Reservations.Domain.Entities;
using TransportPlatform.Modules.Reservations.Domain.Enums;
using TransportPlatform.Modules.Reservations.Infrastructure.Persistence;
using TransportPlatform.Modules.TransportScheduling.Infrastructure.Persistence;
using TransportPlatform.Shared.Contracts.Trips;
using Xunit;

namespace TransportPlatform.Integration.Tests;

[Collection(HostIntegrationCollection.Name)]
public sealed class ReservationHoldApiTests
{
    [Fact]
    public async Task MercadoPagoWebhookAllowsThirtyRequestsAndReturnsProblemDetailsWithRetryAfterOnTheThirtyFirst()
    {
        await using var environment = await ReservationTestEnvironment.StartAsync();
        for (var attempt = 1; attempt <= 30; attempt++)
        {
            using var accepted = await environment.Client.PostAsJsonAsync("/api/v1/payments/mercadopago/webhook",
                new { data = new { id = $"pay_unknown_{attempt}" } });
            Assert.Equal(HttpStatusCode.Unauthorized, accepted.StatusCode);
        }

        using var limited = await environment.Client.PostAsJsonAsync("/api/v1/payments/mercadopago/webhook",
            new { data = new { id = "pay_unknown_31" } });
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal("application/problem+json", limited.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(await limited.Content.ReadAsStringAsync());
        Assert.Equal((int)HttpStatusCode.TooManyRequests, problem.RootElement.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(problem.RootElement.GetProperty("title").GetString()));
        Assert.True(int.TryParse(limited.Headers.RetryAfter?.Delta?.TotalSeconds.ToString("0") ??
            limited.Headers.RetryAfter?.ToString(), out var retryAfter));
        Assert.True(retryAfter > 0);
    }

    [Fact]
    public async Task MercadoPagoWebhookRejectsInvalidHmacAndAcceptsSignedNotification()
    {
        await using var environment = await ReservationTestEnvironment.StartAsync();
        const string secret = "integration-mercadopago-webhook-secret";
        const string paymentId = "payment-not-associated";
        const string requestId = "mp-request-integration";
        const string timestamp = "1730000000";
        using var invalid = new HttpRequestMessage(HttpMethod.Post, "/api/v1/payments/mercadopago/webhook")
        { Content = JsonContent.Create(new { data = new { id = paymentId } }) };
        invalid.Headers.Add("x-request-id", requestId);
        invalid.Headers.Add("x-signature", $"ts={timestamp},v1=00");
        using var rejected = await environment.Client.SendAsync(invalid);
        await AssertProblemDetailsAsync(rejected, HttpStatusCode.Unauthorized);

        var manifest = $"id:{paymentId};request-id:{requestId};ts:{timestamp};";
        var digest = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(manifest))).ToLowerInvariant();
        using var valid = new HttpRequestMessage(HttpMethod.Post, "/api/v1/payments/mercadopago/webhook")
        { Content = JsonContent.Create(new { data = new { id = paymentId } }) };
        valid.Headers.Add("x-request-id", requestId);
        valid.Headers.Add("x-signature", $"ts={timestamp},v1={digest}");
        using var accepted = await environment.Client.SendAsync(valid);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        using var result = JsonDocument.Parse(await accepted.Content.ReadAsStringAsync());
        Assert.Equal("Pending", result.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task PublicMapAndHoldEndpointsReturnExpectedContractsAndStatuses()
    {
        await using var environment = await ReservationTestEnvironment.StartAsync();
        var trip = await environment.FindSeedTripAsync();
        using (var anonymousMap = await environment.Client.GetAsync($"/api/v1/trips/{trip.TripId}/seats"))
            await AssertProblemDetailsAsync(anonymousMap, HttpStatusCode.Unauthorized);
        using (var anonymousHold = await environment.Client.PostAsJsonAsync("/api/v1/reservations/holds", new { tripId = trip.TripId, tripSeatIds = Array.Empty<Guid>() }))
            await AssertProblemDetailsAsync(anonymousHold, HttpStatusCode.Unauthorized);
        using (var anonymousPayment = await environment.Client.PostAsJsonAsync($"/api/v1/reservations/{Guid.NewGuid()}/payments", new { clientRequestId = Guid.NewGuid(), token = "fake-approved" }))
            await AssertProblemDetailsAsync(anonymousPayment, HttpStatusCode.Unauthorized);
        using (var anonymousReservations = await environment.Client.GetAsync("/api/v1/me/reservations"))
            await AssertProblemDetailsAsync(anonymousReservations, HttpStatusCode.Unauthorized);
        using (var anonymousTicketPdf = await environment.Client.GetAsync("/api/v1/me/tickets/RA-T000001/pdf"))
            await AssertProblemDetailsAsync(anonymousTicketPdf, HttpStatusCode.Unauthorized);
        using (var checkoutConfig = await environment.Client.GetAsync("/api/v1/payments/config"))
        {
            Assert.Equal(HttpStatusCode.OK, checkoutConfig.StatusCode);
            var configJson = JsonDocument.Parse(await checkoutConfig.Content.ReadAsStringAsync());
            Assert.Equal("PEN", configJson.RootElement.GetProperty("currency").GetString());
            Assert.DoesNotContain("secret", configJson.RootElement.GetRawText(), StringComparison.OrdinalIgnoreCase);
        }
        await environment.AuthenticatePassengerAsync();
        var passengerToken = environment.Client.DefaultRequestHeaders.Authorization!.Parameter!;
        await environment.AuthenticateAgentAsync();
        using (var agentMap = await environment.Client.GetAsync($"/api/v1/trips/{trip.TripId}/seats"))
            Assert.Equal(HttpStatusCode.OK, agentMap.StatusCode);
        using (var forbiddenPayment = await environment.Client.PostAsJsonAsync($"/api/v1/reservations/{Guid.NewGuid()}/payments", new { clientRequestId = Guid.NewGuid(), token = "fake-approved" }))
            await AssertProblemDetailsAsync(forbiddenPayment, HttpStatusCode.Forbidden);
        using (var forbiddenHold = await environment.Client.PostAsJsonAsync("/api/v1/reservations/holds", new
        {
            tripId = trip.TripId,
            tripSeatIds = Array.Empty<Guid>()
        }))
            await AssertProblemDetailsAsync(forbiddenHold, HttpStatusCode.Forbidden);
        environment.SetBearerToken(passengerToken);
        var mapResponse = await environment.Client.GetAsync($"/api/v1/trips/{trip.TripId}/seats");
        Assert.Equal(HttpStatusCode.OK, mapResponse.StatusCode);
        var mapJson = JsonDocument.Parse(await mapResponse.Content.ReadAsStringAsync());
        var map = mapJson.RootElement;
        Assert.Equal(trip.TripId, map.GetProperty("tripId").GetGuid());
        Assert.Equal(trip.SeatCapacity, map.GetProperty("seats").GetArrayLength());
        Assert.DoesNotContain("passenger", mapJson.RootElement.GetRawText(), StringComparison.OrdinalIgnoreCase);
        var seats = map.GetProperty("seats").EnumerateArray().Take(11).ToArray();
        var seatIds = seats.Take(10).Select(seat => seat.GetProperty("tripSeatId").GetGuid()).ToArray();

        using var holdResponse = await environment.Client.PostAsJsonAsync("/api/v1/reservations/holds", new
        {
            tripId = trip.TripId,
            tripSeatIds = seatIds
        });
        Assert.Equal(HttpStatusCode.OK, holdResponse.StatusCode);
        var hold = await holdResponse.Content.ReadFromJsonAsync<HoldResponse>();
        Assert.NotNull(hold);
        Assert.NotEmpty(hold.HoldToken);
        Assert.Equal(DateTimeOffset.UtcNow.AddMinutes(10).Date, hold.ExpiresAtUtc.Date);

        await environment.AuthenticatePassengerAsync();
        using (var foreignRelease = new HttpRequestMessage(HttpMethod.Delete,
                   $"/api/v1/reservations/holds/{hold.ReservationId}"))
        {
            foreignRelease.Headers.Add("X-Hold-Token", hold.HoldToken);
            using var foreignReleaseResponse = await environment.Client.SendAsync(foreignRelease);
            await AssertProblemDetailsAsync(foreignReleaseResponse, HttpStatusCode.NotFound);
        }
        environment.SetBearerToken(passengerToken);

        using var elevenSeatResponse = await environment.Client.PostAsJsonAsync("/api/v1/reservations/holds", new
        {
            tripId = trip.TripId,
            tripSeatIds = seats.Select(seat => seat.GetProperty("tripSeatId").GetGuid()).ToArray()
        });
        Assert.Equal(HttpStatusCode.BadRequest, elevenSeatResponse.StatusCode);
        Assert.Equal("application/problem+json", elevenSeatResponse.Content.Headers.ContentType?.MediaType);
        await AssertSpanishProblemAsync(elevenSeatResponse, "Solicitud inválida", "Selecciona entre 1 y 10 asientos.");
        using (var emptyHold = await environment.Client.PostAsJsonAsync("/api/v1/reservations/holds", new { tripId = trip.TripId, tripSeatIds = Array.Empty<Guid>() }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, emptyHold.StatusCode);
            await AssertSpanishProblemAsync(emptyHold, "Solicitud inválida", "Selecciona entre 1 y 10 asientos.");
        }
        using (var unknownSeat = await environment.Client.PostAsJsonAsync("/api/v1/reservations/holds", new { tripId = trip.TripId, tripSeatIds = new[] { Guid.NewGuid() } }))
        {
            Assert.Equal(HttpStatusCode.NotFound, unknownSeat.StatusCode);
            await AssertSpanishProblemAsync(unknownSeat, "Asientos no encontrados",
                "Alguno de los asientos ya no existe en este viaje. Vuelve a elegir tus asientos.");
        }
        Assert.Equal(1, await environment.CountActiveReservationsAsync());

        using var conflictedResponse = await environment.Client.PostAsJsonAsync("/api/v1/reservations/holds", new
        {
            tripId = trip.TripId,
            tripSeatIds = new[] { seatIds[0] }
        });
        Assert.Equal(HttpStatusCode.Conflict, conflictedResponse.StatusCode);
        await AssertSpanishProblemAsync(conflictedResponse, "Asiento no disponible", "El asiento ya no está disponible. Elige otro.");

        using var wrongToken = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/reservations/holds/{hold.ReservationId}");
        wrongToken.Headers.Add("X-Hold-Token", "invalid-token");
        using var wrongTokenResponse = await environment.Client.SendAsync(wrongToken);
        Assert.Equal(HttpStatusCode.NotFound, wrongTokenResponse.StatusCode);
        await AssertSpanishProblemAsync(wrongTokenResponse, "Retención no encontrada", "La retención no existe o no te pertenece.");

        using var release = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/reservations/holds/{hold.ReservationId}");
        release.Headers.Add("X-Hold-Token", hold.HoldToken);
        using var releasedResponse = await environment.Client.SendAsync(release);
        Assert.Equal(HttpStatusCode.NoContent, releasedResponse.StatusCode);
        Assert.Empty(await releasedResponse.Content.ReadAsByteArrayAsync());
        Assert.Equal(0, await environment.CountActiveReservationsAsync());

        var passengerPayload = new
        {
            contactPhone = "987654321",
            contactEmail = "ana@example.test",
            whatsappConsent = false,
            passengers = new[]
            {
                new { reservationSeatId = Guid.NewGuid(), documentType = "Dni", documentNumber = "12345678",
                    firstNames = "Ana", lastNames = "Pérez" }
            }
        };
        using (var missingReservation = await environment.Client.PutAsJsonAsync($"/api/v1/reservations/{Guid.NewGuid()}/passengers", passengerPayload))
        {
            Assert.Equal(HttpStatusCode.NotFound, missingReservation.StatusCode);
            await AssertSpanishProblemAsync(missingReservation, "Reserva no encontrada", "La reserva no existe o no te pertenece.");
        }
        using (var inactiveHold = await environment.Client.PutAsJsonAsync($"/api/v1/reservations/{hold.ReservationId}/passengers", passengerPayload))
        {
            Assert.Equal(HttpStatusCode.Conflict, inactiveHold.StatusCode);
            await AssertSpanishProblemAsync(inactiveHold, "La retención ya no está activa",
                "La retención ya no está activa. Vuelve a elegir tus asientos.");
        }

        using var missingMap = await environment.Client.GetAsync($"/api/v1/trips/{Guid.NewGuid()}/seats");
        Assert.Equal(HttpStatusCode.NotFound, missingMap.StatusCode);
        Assert.Contains("application/problem+json", missingMap.Content.Headers.ContentType?.MediaType);
        await AssertSpanishProblemAsync(missingMap, "Viaje no encontrado", "El viaje no existe o ya no está disponible.");

        using var swaggerResponse = await environment.Client.GetAsync("/swagger/v1/swagger.json");
        using var swagger = JsonDocument.Parse(await swaggerResponse.Content.ReadAsStringAsync());
        var paths = swagger.RootElement.GetProperty("paths");
        Assert.True(paths.TryGetProperty("/api/v1/trips/{tripId}/seats", out _));
        Assert.True(paths.TryGetProperty("/api/v1/payments/config", out _));
        Assert.True(paths.TryGetProperty("/api/v1/payments/mercadopago/webhook", out _));
        Assert.True(paths.TryGetProperty("/api/v1/me/reservations", out _));
        Assert.True(paths.TryGetProperty("/api/v1/me/tickets/{code}/pdf", out _));
        var deleteOperation = paths.GetProperty("/api/v1/reservations/holds/{id}").GetProperty("delete");
        Assert.True(deleteOperation.GetProperty("responses").TryGetProperty("204", out _));
    }

    [Fact]
    public async Task FiftyParallelHoldsForSameSeatProduceOneSuccessAndFortyNineConflicts()
    {
        await using var environment = await ReservationTestEnvironment.StartAsync();
        await environment.AuthenticatePassengerAsync();
        var trip = await environment.FindSeedTripAsync();
        var mapResponse = await environment.Client.GetAsync($"/api/v1/trips/{trip.TripId}/seats");
        mapResponse.EnsureSuccessStatusCode();
        var map = await mapResponse.Content.ReadFromJsonAsync<TripSeatMapResponse>();
        var availableSeatId = map!.Seats.First(seat => seat.Status == "Available").TripSeatId;

        var barrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requests = Enumerable.Range(0, 50).Select(async _ =>
        {
            await barrier.Task;
            return await environment.Client.PostAsJsonAsync("/api/v1/reservations/holds", new
            {
                tripId = trip.TripId,
                tripSeatIds = new[] { availableSeatId }
            });
        }).ToArray();
        barrier.SetResult();
        var responses = await Task.WhenAll(requests);
        try
        {
            Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
            Assert.Equal(49, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
            Assert.Single(await environment.GetActiveReservationSeatCountsAsync());
            Assert.All(await environment.GetActiveReservationSeatCountsAsync(), count => Assert.Equal(1, count));
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task ExpirationWorkerReleasesExpiredSeat()
    {
        await using var environment = await ReservationTestEnvironment.StartAsync();
        await environment.AuthenticatePassengerAsync();
        var trip = await environment.FindSeedTripAsync();
        var seatId = await environment.FindAvailableTripSeatAsync(trip.TripId);
        await environment.InsertExpiredHoldAsync(trip, seatId);
        await using var scope = environment.Factory.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<TransportPlatform.Modules.Reservations.Application.Contracts.IReservationRepository>();

        var expired = await repository.ExpireHoldsAsync(DateTimeOffset.UtcNow);

        Assert.Equal(1, expired);
        Assert.Equal(TripSeatStatus.Available, await environment.ReadSeatStatusAsync(seatId));
        Assert.Equal(ReservationStatus.Expired, await environment.ReadReservationStatusAsync());
    }

    private sealed record HoldResponse(Guid ReservationId, string HoldToken, DateTimeOffset ExpiresAtUtc);
    private sealed record TripSeatMapResponse(Guid TripId, SeatResponse[] Seats);
    private sealed record SeatResponse(Guid TripSeatId, string Status);
    private sealed record SeedTrip(Guid TripId, Guid CompanyId, Guid AgencyId, int SeatCapacity);

    private static async Task AssertSpanishProblemAsync(HttpResponseMessage response, string title, string detail)
    {
        var body = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(body);
        Assert.Equal(title, json.RootElement.GetProperty("title").GetString());
        Assert.Equal(detail, json.RootElement.GetProperty("detail").GetString());
        Assert.DoesNotContain("Parameter", body);
    }

    private static async Task AssertProblemDetailsAsync(HttpResponseMessage response, HttpStatusCode expectedStatus)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal((int)expectedStatus, problem.RootElement.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(problem.RootElement.GetProperty("title").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(problem.RootElement.GetProperty("traceId").GetString()));
    }

    private sealed class ReservationTestEnvironment : IAsyncDisposable
    {
        private readonly PostgreSqlContainer _postgres;
        private readonly RedisContainer _redis;
        public IntegrationWebApplicationFactory Factory { get; }
        public HttpClient Client { get; }

        private ReservationTestEnvironment(PostgreSqlContainer postgres, RedisContainer redis,
            IntegrationWebApplicationFactory factory)
        {
            _postgres = postgres;
            _redis = redis;
            Factory = factory;
            Client = factory.CreateClient();
        }

        public static async Task<ReservationTestEnvironment> StartAsync()
        {
            var postgres = new PostgreSqlBuilder().WithImage("postgres:16").WithDatabase("reservation_api")
                .WithUsername("test").WithPassword("test-password").Build();
            var redis = new RedisBuilder().WithImage("redis:7").Build();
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
                ["MERCADOPAGO_WEBHOOK_SECRET"] = "integration-mercadopago-webhook-secret"
            };
            var factory = new IntegrationWebApplicationFactory(settings);
            _ = factory.Server;
            return new ReservationTestEnvironment(postgres, redis, factory);
        }

        public async Task<SeedTrip> FindSeedTripAsync()
        {
            var date = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-5)).DateTime).AddDays(1);
            Guid andesExpressId;
            await using (var scope = Factory.Services.CreateAsyncScope())
            {
                andesExpressId = await scope.ServiceProvider.GetRequiredService<CompaniesAgenciesDbContext>().Companies
                    .Where(company => company.Name == "Andes Express")
                    .Select(company => company.Id)
                    .SingleAsync();
            }

            // Viaje determinista de Ayacucho → Lima: Andes Express, salida local 06:00.
            var response = await Client.GetAsync($"/api/v1/trips/search?origin=Ayacucho&destination=Lima&date={date:yyyy-MM-dd}&companyId={andesExpressId}&departureFrom=06%3A00&departureTo=06%3A00");
            response.EnsureSuccessStatusCode();
            var trips = await response.Content.ReadFromJsonAsync<ScheduledTripSummary[]>();
            var trip = Assert.Single(trips!);
            await using var schedulingScope = Factory.Services.CreateAsyncScope();
            var scheduling = schedulingScope.ServiceProvider.GetRequiredService<TransportSchedulingDbContext>();
            var seatCapacity = await (from scheduled in scheduling.Trips
                                      join vehicle in scheduling.Vehicles on scheduled.VehicleId equals vehicle.Id
                                      join model in scheduling.VehicleModels on vehicle.VehicleModelId equals model.Id
                                      where scheduled.Id == trip.TripId
                                      select model.Capacity).SingleAsync();
            return new SeedTrip(trip.TripId, trip.CompanyId, trip.AgencyId, seatCapacity);
        }

        public async Task AuthenticatePassengerAsync()
        {
            var unique = Guid.NewGuid().ToString("N");
            var registration = new
            {
                firstNames = "Pasajero de reserva",
                lastNames = "Integration",
                documentType = "Dni",
                documentNumber = RandomNumberGenerator.GetInt32(10_000_000, 99_999_999).ToString(),
                email = $"reservation-{unique}@example.test",
                phoneNumber = "999111222",
                password = "Integration-passenger-password",
                termsAccepted = true,
                whatsappConsent = false
            };
            using var registered = await Client.PostAsJsonAsync("/api/v1/auth/register", registration);
            Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
            using var login = await Client.PostAsJsonAsync("/api/v1/auth/login", new { identifier = registration.email, password = registration.password });
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            using var payload = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
            SetBearerToken(payload.RootElement.GetProperty("accessToken").GetString()!);
        }

        public async Task AuthenticateAgentAsync()
        {
            using var login = await Client.PostAsJsonAsync("/api/v1/auth/login", new
            {
                identifier = "agente@andesexpress.test",
                password = "Integration-agent-password"
            });
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            using var payload = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
            SetBearerToken(payload.RootElement.GetProperty("accessToken").GetString()!);
        }

        public void SetBearerToken(string token) => Client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        public async Task<int> CountActiveReservationsAsync()
        {
            await using var scope = Factory.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<ReservationsDbContext>().Reservations
                .CountAsync(reservation => reservation.Status == ReservationStatus.Held);
        }

        public async Task<int[]> GetActiveReservationSeatCountsAsync()
        {
            await using var scope = Factory.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<ReservationsDbContext>().ReservationSeats
                .Where(seat => seat.Status == ReservationStatus.Held)
                .GroupBy(seat => seat.TripSeatId).Select(group => group.Count()).ToArrayAsync();
        }

        public async Task<Guid> FindAvailableTripSeatAsync(Guid tripId)
        {
            await using var scope = Factory.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<ReservationsDbContext>().TripSeats
                .Where(seat => seat.TripId == tripId && seat.Status == TripSeatStatus.Available)
                .Select(seat => seat.Id).FirstAsync();
        }

        public async Task InsertExpiredHoldAsync(SeedTrip trip, Guid seatId)
        {
            await using var scope = Factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ReservationsDbContext>();
            var now = DateTimeOffset.UtcNow.AddMinutes(-11);
            var reservation = Reservation.CreateDigitalHold(Guid.NewGuid(), trip.CompanyId, trip.AgencyId, trip.TripId, Guid.NewGuid(),
                Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("test-token"))), [seatId], now);
            var seat = await db.TripSeats.SingleAsync(item => item.Id == seatId);
            seat.Hold();
            db.Reservations.Add(reservation);
            await db.SaveChangesAsync();
        }

        public async Task<TripSeatStatus> ReadSeatStatusAsync(Guid id)
        {
            await using var scope = Factory.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<ReservationsDbContext>().TripSeats
                .Where(seat => seat.Id == id).Select(seat => seat.Status).SingleAsync();
        }

        public async Task<ReservationStatus> ReadReservationStatusAsync()
        {
            await using var scope = Factory.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<ReservationsDbContext>().Reservations
                .OrderByDescending(item => item.CreatedAtUtc).Select(item => item.Status).FirstAsync();
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await Factory.DisposeAsync();
            await Task.WhenAll(_postgres.DisposeAsync().AsTask(), _redis.DisposeAsync().AsTask());
        }
    }
}
