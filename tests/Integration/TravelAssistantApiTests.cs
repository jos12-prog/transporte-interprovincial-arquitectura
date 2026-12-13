using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;
using Xunit;

namespace TransportPlatform.Integration.Tests;

[Collection(HostIntegrationCollection.Name)]
public sealed class TravelAssistantApiTests
{
    [Fact]
    public async Task FakeProviderReturnsStableContractValidationAndIpRateLimitWithoutAffectingPublicSearch()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16").Build();
        await using var redis = new RedisBuilder().WithImage("redis:7").Build();
        await Task.WhenAll(postgres.StartAsync(), redis.StartAsync());
        using var factory = new IntegrationWebApplicationFactory(Settings(postgres, redis));
        using var client = factory.CreateClient();

        using var success = await client.PostAsJsonAsync("/api/v1/assistant/trip-query", new { message = "Quiero viajar mañana a Huanta" });
        Assert.Equal(HttpStatusCode.OK, success.StatusCode);
        using var body = JsonDocument.Parse(await success.Content.ReadAsStringAsync());
        Assert.True(body.RootElement.GetProperty("aiGenerated").GetBoolean());
        Assert.Equal("Huanta", body.RootElement.GetProperty("interpretation").GetProperty("destination").GetString());
        Assert.NotEmpty(body.RootElement.GetProperty("trips").EnumerateArray());

        using var invalid = await client.PostAsJsonAsync("/api/v1/assistant/trip-query", new { message = "ab" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.StartsWith("application/problem+json", invalid.Content.Headers.ContentType?.ToString());
        using var invalidBody = JsonDocument.Parse(await invalid.Content.ReadAsStringAsync());
        Assert.Equal(400, invalidBody.RootElement.GetProperty("status").GetInt32());

        for (var attempt = 0; attempt < 8; attempt++)
        {
            using var accepted = await client.PostAsJsonAsync("/api/v1/assistant/trip-query", new { message = "Quiero viajar a Huanta" });
            Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        }
        using var limited = await client.PostAsJsonAsync("/api/v1/assistant/trip-query", new { message = "Quiero viajar a Huanta" });
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.Contains("Retry-After"));
        Assert.StartsWith("application/problem+json", limited.Content.Headers.ContentType?.ToString());

        var tomorrow = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-5)).DateTime).AddDays(1);
        using var publicSearch = await client.GetAsync($"/api/v1/trips/search?origin=Ayacucho&destination=Huanta&date={tomorrow:yyyy-MM-dd}");
        Assert.Equal(HttpStatusCode.OK, publicSearch.StatusCode);
    }

    [Fact]
    public async Task ClaudeSelectedWithoutKeyStartsAndReturnsProblemDetails503()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16").Build();
        await using var redis = new RedisBuilder().WithImage("redis:7").Build();
        await Task.WhenAll(postgres.StartAsync(), redis.StartAsync());
        var settings = Settings(postgres, redis);
        settings["ASSISTANT_PROVIDER"] = "Claude";
        settings["ANTHROPIC_API_KEY"] = null;
        using var factory = new IntegrationWebApplicationFactory(settings);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/v1/assistant/trip-query", new { message = "Quiero viajar a Huanta" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.StartsWith("application/problem+json", response.Content.Headers.ContentType?.ToString());
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("El asistente no está disponible. Usa el buscador.", body.RootElement.GetProperty("title").GetString());
        Assert.DoesNotContain("ANTHROPIC_API_KEY", body.RootElement.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ConversationContextCompletesAContinuationWithoutSendingContextToTheProvider()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16").Build();
        await using var redis = new RedisBuilder().WithImage("redis:7").Build();
        await Task.WhenAll(postgres.StartAsync(), redis.StartAsync());
        using var factory = new IntegrationWebApplicationFactory(Settings(postgres, redis));
        using var client = factory.CreateClient();
        var todayLima = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Lima")).DateTime);
        var tomorrow = todayLima.AddDays(1);

        using var response = await client.PostAsJsonAsync("/api/v1/assistant/trip-query", new
        {
            message = "¿Y para mañana?",
            context = new
            {
                origin = "Ayacucho",
                destination = "Huanta",
                date = todayLima,
                departureFrom = "06:00",
                departureTo = "14:00",
                maxPrice = 50
            }
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var interpretation = body.RootElement.GetProperty("interpretation");
        Assert.Equal("Ayacucho", interpretation.GetProperty("origin").GetString());
        Assert.Equal("Huanta", interpretation.GetProperty("destination").GetString());
        Assert.Equal(tomorrow.ToString("yyyy-MM-dd"), interpretation.GetProperty("date").GetString());
        Assert.Equal("06:00", interpretation.GetProperty("departureFrom").GetString());
        Assert.Equal("14:00", interpretation.GetProperty("departureTo").GetString());
        Assert.Equal(50, interpretation.GetProperty("maxPrice").GetDecimal());
        Assert.NotEmpty(body.RootElement.GetProperty("trips").EnumerateArray());
    }

    [Fact]
    public async Task FaqReturnsFixedAnswerAndTopicWithoutTrips()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16").Build();
        await using var redis = new RedisBuilder().WithImage("redis:7").Build();
        await Task.WhenAll(postgres.StartAsync(), redis.StartAsync());
        using var factory = new IntegrationWebApplicationFactory(Settings(postgres, redis));
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/v1/assistant/trip-query", new { message = "¿Aceptan Yape?" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("metodos_pago", body.RootElement.GetProperty("faqTopic").GetString());
        Assert.Equal("Por ahora se paga con tarjeta de crédito o débito mediante Mercado Pago. En la agencia también puedes pagar en ventanilla.", body.RootElement.GetProperty("reply").GetString());
        Assert.Empty(body.RootElement.GetProperty("trips").EnumerateArray());
    }

    private static Dictionary<string, string?> Settings(PostgreSqlContainer postgres, RedisContainer redis) => new()
    {
        ["POSTGRES_CONNECTION_STRING"] = postgres.GetConnectionString(),
        ["POSTGRES_HOST"] = postgres.Hostname,
        ["POSTGRES_PORT"] = postgres.GetMappedPublicPort(5432).ToString(),
        ["REDIS_HOST"] = redis.Hostname,
        ["REDIS_PORT"] = redis.GetMappedPublicPort(6379).ToString(),
        ["RABBITMQ_HOST"] = "127.0.0.1",
        ["RABBITMQ_PORT"] = "1",
        ["ASSISTANT_PROVIDER"] = "Fake"
    };
}
