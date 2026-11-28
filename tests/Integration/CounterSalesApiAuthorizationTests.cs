using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Testcontainers.PostgreSql;
using Xunit;

namespace TransportPlatform.Integration.Tests;

[Collection(HostIntegrationCollection.Name)]
public sealed class CounterSalesApiAuthorizationTests
{
    [Fact]
    public async Task CounterSalesEndpointsEnforceAuthenticationRoleAndAgencyScope()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16")
            .WithDatabase("counter_sales_api").WithUsername("test").WithPassword("test-password").Build();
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

        var agencyId = Guid.NewGuid();
        using var anonymous = await client.GetAsync($"/api/v1/staff/agencies/{agencyId}/departures");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        await AssertProblemAsync(anonymous, HttpStatusCode.Unauthorized);

        var superAdminToken = await LoginAsync(client, "superadmin@rutaandina.test", "Integration-superadmin-password");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", superAdminToken);
        using var superAdmin = await client.GetAsync($"/api/v1/staff/agencies/{agencyId}/departures");
        Assert.Equal(HttpStatusCode.Forbidden, superAdmin.StatusCode);
        await AssertProblemAsync(superAdmin, HttpStatusCode.Forbidden);

        var agentToken = await LoginAsync(client, "agente@andesexpress.test", "Integration-agent-password");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", agentToken);
        using var agencyListResponse = await client.GetAsync("/api/v1/staff/agencies");
        Assert.Equal(HttpStatusCode.OK, agencyListResponse.StatusCode);
        using var agencyList = JsonDocument.Parse(await agencyListResponse.Content.ReadAsStringAsync());
        agencyId = agencyList.RootElement[0].GetProperty("agencyId").GetGuid();

        using var assigned = await client.GetAsync($"/api/v1/staff/agencies/{agencyId}/departures");
        Assert.Equal(HttpStatusCode.OK, assigned.StatusCode);
        using var outside = await client.GetAsync($"/api/v1/staff/agencies/{Guid.NewGuid()}/departures");
        Assert.Equal(HttpStatusCode.Forbidden, outside.StatusCode);
        await AssertProblemAsync(outside, HttpStatusCode.Forbidden);

        using var invalidSale = await client.PostAsJsonAsync($"/api/v1/staff/agencies/{agencyId}/counter-sales", new
        {
            clientRequestId = Guid.NewGuid(), tripId = Guid.NewGuid(), tripSeatIds = new[] { Guid.NewGuid() },
            passengers = new[] { new { dni = "123", firstNames = "Test", lastNames = "Passenger", phone = (string?)null } },
            paymentMethod = "Unknown", amountReceived = (decimal?)null, operationCode = (string?)null
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidSale.StatusCode);
        await AssertProblemAsync(invalidSale, HttpStatusCode.BadRequest);

        using var missingPhone = await client.PostAsJsonAsync($"/api/v1/staff/agencies/{agencyId}/counter-sales", new
        {
            clientRequestId = Guid.NewGuid(), tripId = Guid.NewGuid(), tripSeatIds = new[] { Guid.NewGuid() },
            passengers = new[] { new { dni = (string?)null, firstNames = "[Prueba] Test", lastNames = "[Prueba] Passenger", phone = (string?)null } },
            paymentMethod = "Cash", amountReceived = 10m, operationCode = (string?)null
        });
        Assert.Equal(HttpStatusCode.BadRequest, missingPhone.StatusCode);
        await AssertProblemAsync(missingPhone, HttpStatusCode.BadRequest);

        using var unknownTrip = await client.PostAsJsonAsync($"/api/v1/staff/agencies/{agencyId}/counter-sales", new
        {
            clientRequestId = Guid.NewGuid(), tripId = Guid.NewGuid(), tripSeatIds = new[] { Guid.NewGuid() },
            passengers = new[] { new { dni = "12345678", firstNames = "[Prueba] Test", lastNames = "[Prueba] Passenger", phone = "987654321" } },
            paymentMethod = "Cash", amountReceived = 10m, operationCode = (string?)null
        });
        Assert.Equal(HttpStatusCode.NotFound, unknownTrip.StatusCode);
        await AssertProblemAsync(unknownTrip, HttpStatusCode.NotFound);

        var unknownSaleId = Guid.NewGuid();
        using var otherAgentSale = await client.GetAsync($"/api/v1/staff/agencies/{agencyId}/counter-sales/{unknownSaleId}");
        Assert.Equal(HttpStatusCode.NotFound, otherAgentSale.StatusCode);
        await AssertProblemAsync(otherAgentSale, HttpStatusCode.NotFound);
        using var otherAgentPdf = await client.GetAsync($"/api/v1/staff/agencies/{agencyId}/counter-sales/{unknownSaleId}/tickets.pdf");
        Assert.Equal(HttpStatusCode.NotFound, otherAgentPdf.StatusCode);
        await AssertProblemAsync(otherAgentPdf, HttpStatusCode.NotFound);
    }

    private static async Task<string> LoginAsync(HttpClient client, string identifier, string password)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { identifier, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("accessToken").GetString()!;
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode expectedStatus)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal((int)expectedStatus, document.RootElement.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(document.RootElement.GetProperty("title").GetString()));
    }
}
