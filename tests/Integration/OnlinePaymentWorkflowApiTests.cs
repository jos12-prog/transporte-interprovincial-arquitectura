using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;
using TransportPlatform.Modules.CompaniesAgencies.Infrastructure.Persistence;
using TransportPlatform.Modules.Reservations.Infrastructure.Persistence;
using TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence;
using TransportPlatform.Shared.Contracts.Trips;
using Xunit;

namespace TransportPlatform.Integration.Tests;

[Collection(HostIntegrationCollection.Name)]
public sealed class OnlinePaymentWorkflowApiTests
{
    [Fact]
    public async Task PassengerCanPayAndQueryOwnTicketsWhileDeclinesErrorsAndForeignReservationsRemainIsolated()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16")
            .WithDatabase("online_payment_workflow").WithUsername("test").WithPassword("test-password").Build();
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

        using (var configurationResponse = await client.GetAsync("/api/v1/payments/config"))
        {
            configurationResponse.EnsureSuccessStatusCode();
            var configurationBody = await configurationResponse.Content.ReadAsStringAsync();
            using var configurationJson = JsonDocument.Parse(configurationBody);
            Assert.Equal("APP_USR_test_integration", configurationJson.RootElement.GetProperty("publicKey").GetString());
            Assert.Equal("PEN", configurationJson.RootElement.GetProperty("currency").GetString());
            Assert.Equal("decimal", configurationJson.RootElement.GetProperty("amountUnit").GetString());
            Assert.Equal("Fake", configurationJson.RootElement.GetProperty("provider").GetString());
            Assert.DoesNotContain("AccessToken", configurationBody, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("WebhookSecret", configurationBody, StringComparison.OrdinalIgnoreCase);
        }

        var passengerToken = await RegisterPassengerAsync(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", passengerToken);
        var trip = await FindSeedTripAsync(client, factory);
        using var mapResponse = await client.GetAsync($"/api/v1/trips/{trip.TripId}/seats");
        mapResponse.EnsureSuccessStatusCode();
        using var mapJson = JsonDocument.Parse(await mapResponse.Content.ReadAsStringAsync());
        var availableSeats = mapJson.RootElement.GetProperty("seats").EnumerateArray()
            .Where(item => item.GetProperty("status").GetString() == "Available")
            .Take(3).Select(item => item.GetProperty("tripSeatId").GetGuid()).ToArray();
        Assert.Equal(3, availableSeats.Length);

        var approved = await CreateReadyHoldAsync(client, trip.TripId, availableSeats[0]);
        var rejected = await CreateReadyHoldAsync(client, trip.TripId, availableSeats[1]);
        var errored = await CreateReadyHoldAsync(client, trip.TripId, availableSeats[2]);

        using (var invalidDni = await client.PutAsJsonAsync($"/api/v1/reservations/{errored.ReservationId}/passengers", new
        {
            contactPhone = "987654321",
            contactEmail = "payment-passenger@example.test",
            whatsappConsent = false,
            passengers = new[]
            {
                new { reservationSeatId = errored.ReservationSeatId, documentType = "Dni", documentNumber = "1234567",
                    firstNames = "[Prueba] Ana", lastNames = "Pasajera" }
            }
        }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, invalidDni.StatusCode);
            Assert.Equal("application/problem+json", invalidDni.Content.Headers.ContentType?.MediaType);
            var invalidBody = await invalidDni.Content.ReadAsStringAsync();
            using var invalidJson = JsonDocument.Parse(invalidBody);
            Assert.Contains("El DNI debe tener 8 dígitos.", invalidJson.RootElement.GetProperty("detail").GetString());
            Assert.DoesNotContain("Parameter", invalidBody);
            Assert.DoesNotContain("must contain", invalidBody);
        }

        await using (var schedulingScope = factory.Services.CreateAsyncScope())
        {
            var scheduling = schedulingScope.ServiceProvider.GetRequiredService<TransportPlatform.Modules.TransportScheduling.Infrastructure.Persistence.TransportSchedulingDbContext>();
            var scheduledTrip = await scheduling.Trips.SingleAsync(item => item.Id == trip.TripId);
            typeof(TransportPlatform.Modules.TransportScheduling.Domain.Entities.Trip)
                .GetProperty(nameof(TransportPlatform.Modules.TransportScheduling.Domain.Entities.Trip.DepartureAtUtc))!
                .SetValue(scheduledTrip, DateTimeOffset.UtcNow.AddMinutes(-1));
            await scheduling.SaveChangesAsync();
        }
        using (var departedHold = await client.PostAsJsonAsync("/api/v1/reservations/holds", new
        {
            tripId = trip.TripId,
            tripSeatIds = new[] { availableSeats[0] }
        }))
        {
            Assert.Equal(HttpStatusCode.Conflict, departedHold.StatusCode);
            Assert.Equal("application/problem+json", departedHold.Content.Headers.ContentType?.MediaType);
            using var problem = JsonDocument.Parse(await departedHold.Content.ReadAsStringAsync());
            Assert.Equal("El viaje ya partió o no está disponible.", problem.RootElement.GetProperty("detail").GetString());
        }
        using (var departedPayment = await StartPaymentAsync(client, approved.ReservationId,
                   Guid.NewGuid(), "tkn_test_approve"))
        {
            Assert.Equal(HttpStatusCode.Conflict, departedPayment.StatusCode);
            Assert.Equal("application/problem+json", departedPayment.Content.Headers.ContentType?.MediaType);
            using var problem = JsonDocument.Parse(await departedPayment.Content.ReadAsStringAsync());
            Assert.Equal("El viaje ya partió o no está disponible.", problem.RootElement.GetProperty("detail").GetString());
        }
        await using (var paymentScope = factory.Services.CreateAsyncScope())
        {
            var payments = paymentScope.ServiceProvider.GetRequiredService<SalesPaymentsDbContext>();
            Assert.Equal(0, await payments.Payments.CountAsync());
        }
        await using (var schedulingScope = factory.Services.CreateAsyncScope())
        {
            var scheduling = schedulingScope.ServiceProvider.GetRequiredService<TransportPlatform.Modules.TransportScheduling.Infrastructure.Persistence.TransportSchedulingDbContext>();
            var scheduledTrip = await scheduling.Trips.SingleAsync(item => item.Id == trip.TripId);
            typeof(TransportPlatform.Modules.TransportScheduling.Domain.Entities.Trip)
                .GetProperty(nameof(TransportPlatform.Modules.TransportScheduling.Domain.Entities.Trip.DepartureAtUtc))!
                .SetValue(scheduledTrip, trip.DepartureAtUtc);
            await scheduling.SaveChangesAsync();
        }

        var paymentRequestId = Guid.NewGuid();
        using var approvedResponse = await StartPaymentAsync(client, approved.ReservationId,
            paymentRequestId, "tkn_test_approve");
        Assert.Equal(HttpStatusCode.OK, approvedResponse.StatusCode);
        using var approvedJson = JsonDocument.Parse(await approvedResponse.Content.ReadAsStringAsync());
        Assert.Equal("Approved", approvedJson.RootElement.GetProperty("status").GetString());

        using var idempotentResponse = await StartPaymentAsync(client, approved.ReservationId,
            paymentRequestId, "tkn_test_approve");
        Assert.Equal(HttpStatusCode.OK, idempotentResponse.StatusCode);
        using var idempotentJson = JsonDocument.Parse(await idempotentResponse.Content.ReadAsStringAsync());
        Assert.Equal(approvedJson.RootElement.GetProperty("paymentId").GetGuid(),
            idempotentJson.RootElement.GetProperty("paymentId").GetGuid());

        using var rejectedResponse = await StartPaymentAsync(client, rejected.ReservationId,
            Guid.NewGuid(), "tkn_test_decline");
        Assert.Equal(HttpStatusCode.OK, rejectedResponse.StatusCode);
        using var rejectedJson = JsonDocument.Parse(await rejectedResponse.Content.ReadAsStringAsync());
        Assert.Equal("Rejected", rejectedJson.RootElement.GetProperty("status").GetString());
        using var retriedApproval = await StartPaymentAsync(client, rejected.ReservationId,
            Guid.NewGuid(), "tkn_test_approve");
        Assert.Equal(HttpStatusCode.OK, retriedApproval.StatusCode);
        using var retriedApprovalJson = JsonDocument.Parse(await retriedApproval.Content.ReadAsStringAsync());
        Assert.Equal("Approved", retriedApprovalJson.RootElement.GetProperty("status").GetString());

        using var errorResponse = await StartPaymentAsync(client, errored.ReservationId,
            Guid.NewGuid(), "tkn_test_error");
        Assert.Equal(HttpStatusCode.OK, errorResponse.StatusCode);
        using var errorJson = JsonDocument.Parse(await errorResponse.Content.ReadAsStringAsync());
        Assert.Equal("Error", errorJson.RootElement.GetProperty("status").GetString());

        using var reservationsResponse = await client.GetAsync("/api/v1/me/reservations");
        reservationsResponse.EnsureSuccessStatusCode();
        using var reservationsJson = JsonDocument.Parse(await reservationsResponse.Content.ReadAsStringAsync());
        var confirmed = reservationsJson.RootElement.EnumerateArray().Single(item =>
            item.GetProperty("reservationId").GetGuid() == approved.ReservationId);
        var ticket = Assert.Single(confirmed.GetProperty("tickets").EnumerateArray());
        Assert.Equal("Confirmed", confirmed.GetProperty("status").GetString());
        var ticketCode = ticket.GetProperty("ticketCode").GetString();
        Assert.False(string.IsNullOrWhiteSpace(ticketCode));
        using var pdf = await client.GetAsync($"/api/v1/me/tickets/{ticketCode}/pdf");
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(await pdf.Content.ReadAsByteArrayAsync()));
        using var qr = await client.GetAsync($"/api/v1/me/tickets/{ticketCode}/qr");
        Assert.Equal("image/svg+xml", qr.Content.Headers.ContentType?.MediaType);
        var qrSvg = await qr.Content.ReadAsStringAsync();
        Assert.Contains("<svg", qrSvg);
        Assert.DoesNotContain("12345678", qrSvg);

        // A different passenger receives no indication that the first passenger's reservation exists.
        var otherPassengerToken = await RegisterPassengerAsync(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", otherPassengerToken);
        using var foreignPayment = await StartPaymentAsync(client, approved.ReservationId,
            Guid.NewGuid(), "tkn_test_approve");
        Assert.Equal(HttpStatusCode.NotFound, foreignPayment.StatusCode);
        using var foreignPdf = await client.GetAsync($"/api/v1/me/tickets/{ticketCode}/pdf");
        Assert.Equal(HttpStatusCode.NotFound, foreignPdf.StatusCode);
        using var foreignQr = await client.GetAsync($"/api/v1/me/tickets/{ticketCode}/qr");
        Assert.Equal(HttpStatusCode.NotFound, foreignQr.StatusCode);
        using var foreignReservations = await client.GetAsync("/api/v1/me/reservations");
        foreignReservations.EnsureSuccessStatusCode();
        using var foreignReservationsJson = JsonDocument.Parse(await foreignReservations.Content.ReadAsStringAsync());
        Assert.Empty(foreignReservationsJson.RootElement.EnumerateArray());

        await using var scope = factory.Services.CreateAsyncScope();
        var sales = scope.ServiceProvider.GetRequiredService<SalesPaymentsDbContext>();
        Assert.Equal(1, await sales.Payments.CountAsync(item => item.ReservationId == approved.ReservationId));
        Assert.Equal(1, await sales.Sales.CountAsync(item => item.Payment.ReservationId == approved.ReservationId));
    }

    private static async Task<(Guid ReservationId, Guid ReservationSeatId)> CreateReadyHoldAsync(HttpClient client,
        Guid tripId, Guid tripSeatId)
    {
        using var holdResponse = await client.PostAsJsonAsync("/api/v1/reservations/holds", new
        {
            tripId,
            tripSeatIds = new[] { tripSeatId }
        });
        Assert.Equal(HttpStatusCode.OK, holdResponse.StatusCode);
        using var holdJson = JsonDocument.Parse(await holdResponse.Content.ReadAsStringAsync());
        var reservationId = holdJson.RootElement.GetProperty("reservationId").GetGuid();

        using var listResponse = await client.GetAsync("/api/v1/me/reservations");
        listResponse.EnsureSuccessStatusCode();
        using var listJson = JsonDocument.Parse(await listResponse.Content.ReadAsStringAsync());
        var reservation = listJson.RootElement.EnumerateArray().Single(item =>
            item.GetProperty("reservationId").GetGuid() == reservationId);
        var reservationSeatId = Assert.Single(reservation.GetProperty("tickets").EnumerateArray())
            .GetProperty("reservationSeatId").GetGuid();
        using var update = await client.PutAsJsonAsync($"/api/v1/reservations/{reservationId}/passengers", new
        {
            contactPhone = "987654321",
            contactEmail = "payment-passenger@example.test",
            whatsappConsent = false,
            passengers = new[]
            {
                new { reservationSeatId, documentType = "Dni", documentNumber = "12345678",
                    firstNames = "[Prueba] Ana", lastNames = "Pasajera" }
            }
        });
        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        return (reservationId, reservationSeatId);
    }

    private static Task<HttpResponseMessage> StartPaymentAsync(HttpClient client, Guid reservationId,
        Guid requestId, string token) => client.PostAsJsonAsync($"/api/v1/reservations/{reservationId}/payments",
        new { clientRequestId = requestId, token });

    private static async Task<string> RegisterPassengerAsync(HttpClient client)
    {
        var id = Guid.NewGuid().ToString("N");
        var email = $"payment-{id}@example.test";
        using var register = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            firstNames = "Pasajero de pagos",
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
