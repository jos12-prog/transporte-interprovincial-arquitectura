using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Testcontainers.PostgreSql;
using Xunit;

namespace TransportPlatform.Integration.Tests;

[Collection(HostIntegrationCollection.Name)]
public sealed class StaffAccountStateApiTests
{
    [Fact]
    public async Task TemporaryPasswordCanOnlyAccessMeAndChangePasswordAndInactiveAccountIsImmediatelyBlocked()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16")
            .WithDatabase("staff_account_state").WithUsername("test").WithPassword("test-password").Build();
        await postgres.StartAsync();
        using var factory = new IntegrationWebApplicationFactory(new Dictionary<string, string?>
        {
            ["POSTGRES_CONNECTION_STRING"] = postgres.GetConnectionString()
        });
        using var client = factory.CreateClient();
        var superAdminToken = await LoginAsync(client, "superadmin@rutaandina.test", "Integration-superadmin-password");
        client.DefaultRequestHeaders.Authorization = new("Bearer", superAdminToken);

        using var companyResponse = await client.GetAsync("/api/v1/admin/companies");
        using var companyList = JsonDocument.Parse(await companyResponse.Content.ReadAsStringAsync());
        var companyId = companyList.RootElement[0].GetProperty("companyId").GetGuid();
        using var agencyResponse = await client.GetAsync($"/api/v1/admin/companies/{companyId}/agencies");
        using var agencyList = JsonDocument.Parse(await agencyResponse.Content.ReadAsStringAsync());
        var agencyId = agencyList.RootElement[0].GetProperty("agencyId").GetGuid();

        using var create = await client.PostAsJsonAsync("/api/v1/admin/staff-users", new
        {
            details = new { firstNames = "Prueba", lastNames = "Temporal", dni = (string?)null,
                email = "temporary-admin@example.test", phoneNumber = "987654321" },
            companyId,
            agencyIds = new[] { agencyId },
            allowNoAgencies = false
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var createJson = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        var userId = createJson.RootElement.GetProperty("user").GetProperty("id").GetGuid();
        var temporaryPassword = createJson.RootElement.GetProperty("temporaryPassword").GetString()!;

        var temporaryToken = await LoginAsync(client, "temporary-admin@example.test", temporaryPassword);
        Assert.Equal(1, DecodePayload(temporaryToken).GetProperty("pwd_change").GetInt32());
        client.DefaultRequestHeaders.Authorization = new("Bearer", temporaryToken);
        using var meWhileForced = await client.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.OK, meWhileForced.StatusCode);
        using var blocked = await client.GetAsync("/api/v1/staff/agencies");
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        using var blockedJson = JsonDocument.Parse(await blocked.Content.ReadAsStringAsync());
        Assert.Equal("PASSWORD_CHANGE_REQUIRED", blockedJson.RootElement.GetProperty("code").GetString());

        using var changed = await client.PostAsJsonAsync("/api/v1/auth/change-password",
            new { currentPassword = temporaryPassword, newPassword = "NewSecurePassword123!" });
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        using var changedJson = JsonDocument.Parse(await changed.Content.ReadAsStringAsync());
        var freshToken = changedJson.RootElement.GetProperty("accessToken").GetString()!;
        Assert.False(DecodePayload(freshToken).TryGetProperty("pwd_change", out _));

        client.DefaultRequestHeaders.Authorization = new("Bearer", superAdminToken);
        using var disabled = await client.PatchAsJsonAsync($"/api/v1/admin/staff-users/{userId}/active", new { isActive = false });
        Assert.Equal(HttpStatusCode.OK, disabled.StatusCode);
        client.DefaultRequestHeaders.Authorization = new("Bearer", freshToken);
        using var inactiveMe = await client.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.Forbidden, inactiveMe.StatusCode);
        using var inactiveJson = JsonDocument.Parse(await inactiveMe.Content.ReadAsStringAsync());
        Assert.Equal("ACCOUNT_INACTIVE", inactiveJson.RootElement.GetProperty("code").GetString());

        client.DefaultRequestHeaders.Authorization = null;
        using var inactiveLogin = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            identifier = "temporary-admin@example.test", password = "NewSecurePassword123!"
        });
        Assert.Equal(HttpStatusCode.Forbidden, inactiveLogin.StatusCode);
    }

    private static async Task<string> LoginAsync(HttpClient client, string email, string password)
    {
        client.DefaultRequestHeaders.Authorization = null;
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { identifier = email, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("accessToken").GetString()!;
    }

    private static JsonElement DecodePayload(string token)
    {
        var encoded = token.Split('.')[1].Replace('-', '+').Replace('_', '/');
        encoded += (encoded.Length % 4) switch { 2 => "==", 3 => "=", _ => string.Empty };
        using var json = JsonDocument.Parse(Convert.FromBase64String(encoded));
        return json.RootElement.Clone();
    }
}
