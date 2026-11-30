using Microsoft.AspNetCore.Http;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Testcontainers.Redis;
using Xunit;

namespace TransportPlatform.Integration.Tests;

[Collection(HostIntegrationCollection.Name)]
public sealed class HealthEndpointTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16")
        .WithDatabase("health")
        .WithUsername("test")
        .WithPassword("test-password")
        .Build();
    private readonly RedisContainer _redis = new RedisBuilder().WithImage("redis:7").Build();
    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder().WithImage("rabbitmq:3-management").WithUsername("test").WithPassword("test-password").Build();

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync(), _rabbitMq.StartAsync());
    }

    public async Task DisposeAsync()
    {
        await Task.WhenAll(_postgres.DisposeAsync().AsTask(), _redis.DisposeAsync().AsTask(), _rabbitMq.DisposeAsync().AsTask());
    }

    [Fact]
    public async Task HealthIsHealthyWhenAllContainersAreReachable()
    {
        var redisPort = _redis.GetMappedPublicPort(6379);
        using var factory = CreateFactory(redisPort);
        using var client = factory.CreateClient();

        HttpResponseMessage response = null!;
        var body = string.Empty;
        for (var attempt = 0; attempt < 30; attempt++)
        {
            response = await client.GetAsync("/health");
            body = await response.Content.ReadAsStringAsync();
            if ((int)response.StatusCode == StatusCodes.Status200OK) break;
            await Task.Delay(TimeSpan.FromSeconds(1));
        }

        Assert.True(
            (int)response.StatusCode == StatusCodes.Status200OK,
            $"Expected HTTP 200 but received {(int)response.StatusCode}. Health payload: {body}");
        Assert.Contains("\"postgresql\":\"healthy\"", body);
        Assert.Contains("\"redis\":\"healthy\"", body);
        Assert.Contains("\"rabbitmq\":\"healthy\"", body);
        Assert.Contains("\"notification_workers\":\"healthy\"", body);
        Assert.DoesNotContain("test-password", body);
        Assert.DoesNotContain("Host=", body);
    }

    [Fact]
    public async Task HealthIsUnavailableWhenOneContainerEndpointCannotBeReached()
    {
        using var factory = CreateFactory(redisPort: 1);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, (int)response.StatusCode);
        Assert.Contains("\"redis\":\"unhealthy\"", body);
        Assert.DoesNotContain("test-password", body);
        Assert.DoesNotContain("Host=", body);
    }

    private IntegrationWebApplicationFactory CreateFactory(int redisPort)
    {
        var values = GetContainerEnvironment(redisPort);
        return new IntegrationWebApplicationFactory(values);
    }

    private Dictionary<string, string?> GetContainerEnvironment(int redisPort) => new()
    {
        ["POSTGRES_HOST"] = _postgres.Hostname,
        ["POSTGRES_PORT"] = _postgres.GetMappedPublicPort(5432).ToString(),
        ["POSTGRES_CONNECTION_STRING"] = _postgres.GetConnectionString(),
        ["REDIS_HOST"] = _redis.Hostname,
        ["REDIS_PORT"] = redisPort.ToString(),
        ["RABBITMQ_HOST"] = _rabbitMq.Hostname,
        ["RABBITMQ_PORT"] = _rabbitMq.GetMappedPublicPort(5672).ToString(),
        ["RABBITMQ_USER"] = "test",
        ["RABBITMQ_PASSWORD"] = "test-password",
    };
}
