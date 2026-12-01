using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Testcontainers.PostgreSql;
using Xunit;

namespace TransportPlatform.Integration.Tests;

[Collection(HostIntegrationCollection.Name)]
public sealed class StaffAccountsProvisioningApiTests
{
    [Fact]
    public async Task CompanyAndInitialAdministratorAreAtomicAndNewAgenciesAreAssignedToActiveAdministrators()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16")
            .WithDatabase("staff_accounts").WithUsername("test").WithPassword("test-password").Build();
        await postgres.StartAsync();
        using var factory = new IntegrationWebApplicationFactory(new Dictionary<string, string?>
        {
            ["POSTGRES_CONNECTION_STRING"] = postgres.GetConnectionString()
        });
        using var client = factory.CreateClient();
        var superAdminToken = await LoginAsync(client, "superadmin@rutaandina.test", "Integration-superadmin-password");
        client.DefaultRequestHeaders.Authorization = new("Bearer", superAdminToken);

        const string initialAdminEmail = "initial-admin@example.test";
        using var createdCompany = await client.PostAsJsonAsync("/api/v1/admin/companies", new
        {
            name = "[Prueba] Transporte Inicial",
            taxId = "20987654321",
            contactName = "Contacto",
            contactPhone = "987654321",
            initialAdministrator = new
            {
                firstNames = "Rosa María", lastNames = "Quispe Huamán", dni = (string?)null,
                email = initialAdminEmail, phoneNumber = "987654321"
            }
        });
        Assert.Equal(HttpStatusCode.Created, createdCompany.StatusCode);
        using var createdJson = JsonDocument.Parse(await createdCompany.Content.ReadAsStringAsync());
        var companyId = createdJson.RootElement.GetProperty("company").GetProperty("companyId").GetGuid();
        Assert.False(string.IsNullOrWhiteSpace(createdJson.RootElement.GetProperty("temporaryPassword").GetString()));

        using var createdAgency = await client.PostAsJsonAsync($"/api/v1/admin/companies/{companyId}/agencies",
            new { name = "[Prueba] Agencia Huamanga", city = "Ayacucho", address = "Terminal", phone = "987654321" });
        Assert.Equal(HttpStatusCode.Created, createdAgency.StatusCode);
        using var agencyJson = JsonDocument.Parse(await createdAgency.Content.ReadAsStringAsync());
        var agencyId = agencyJson.RootElement.GetProperty("agencyId").GetGuid();

        var temporaryPassword = createdJson.RootElement.GetProperty("temporaryPassword").GetString()!;
        var adminToken = await LoginAsync(client, initialAdminEmail, temporaryPassword);
        client.DefaultRequestHeaders.Authorization = new("Bearer", adminToken);
        using var me = await client.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        using var meJson = JsonDocument.Parse(await me.Content.ReadAsStringAsync());
        Assert.Equal(companyId, meJson.RootElement.GetProperty("companyId").GetGuid());
        Assert.Contains(agencyId, meJson.RootElement.GetProperty("agencyIds").EnumerateArray().Select(value => value.GetGuid()));

        client.DefaultRequestHeaders.Authorization = new("Bearer", superAdminToken);
        using var rollback = await client.PostAsJsonAsync("/api/v1/admin/companies", new
        {
            name = "[Prueba] Debe revertirse",
            taxId = "20987654322",
            initialAdministrator = new
            {
                firstNames = "Duplicado", lastNames = "Duplicado", dni = (string?)null,
                email = initialAdminEmail, phoneNumber = "987654321"
            }
        });
        Assert.Equal(HttpStatusCode.Conflict, rollback.StatusCode);
        using var companiesResponse = await client.GetAsync("/api/v1/admin/companies");
        using var companiesJson = JsonDocument.Parse(await companiesResponse.Content.ReadAsStringAsync());
        Assert.DoesNotContain(companiesJson.RootElement.EnumerateArray(), company =>
            company.GetProperty("name").GetString() == "[Prueba] Debe revertirse");
    }

    private static async Task<string> LoginAsync(HttpClient client, string email, string password)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { identifier = email, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("accessToken").GetString()!;
    }
}
