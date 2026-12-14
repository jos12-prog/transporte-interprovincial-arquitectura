using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;
using Xunit;

namespace TransportPlatform.Integration.Tests;

[Collection(HostIntegrationCollection.Name)]
public sealed class TravelAssistantForwardedHeadersTests
{
    [Fact]
    public async Task TrustedProxyUsesForwardedClientIpForIndependentAssistantBuckets()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16").Build();
        await using var redis = new RedisBuilder().WithImage("redis:7").Build();
        await Task.WhenAll(postgres.StartAsync(), redis.StartAsync());
        var settings = Settings(postgres, redis, "127.0.0.1/32,::1/128");
        using var factory = new IntegrationWebApplicationFactory(settings).WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<IStartupFilter>(new RemoteIpAddressStartupFilter(IPAddress.Loopback))));
        using var secondFactory = new IntegrationWebApplicationFactory(settings).WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<IStartupFilter>(new RemoteIpAddressStartupFilter(IPAddress.Loopback))));
        using var client = factory.CreateClient();
        using var secondClient = secondFactory.CreateClient();

        for (var i = 0; i < 10; i++)
        {
            var target = i % 2 == 0 ? client : secondClient;
            Assert.Equal(HttpStatusCode.OK, (await SendAsync(target, "198.51.100.10")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await SendAsync(target, "198.51.100.11")).StatusCode);
        }
        using var limited = await SendAsync(secondClient, "198.51.100.10");
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.Contains("Retry-After"));
    }

    [Fact]
    public async Task RedisUnavailableForRateLimitedRequestReturnsProblemDetails503()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16").Build();
        await using var redis = new RedisBuilder().WithImage("redis:7").Build();
        await Task.WhenAll(postgres.StartAsync(), redis.StartAsync());
        var settings = Settings(postgres, redis, "127.0.0.1/32,::1/128");
        using var factory = new IntegrationWebApplicationFactory(settings).WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<IStartupFilter>(new RemoteIpAddressStartupFilter(IPAddress.Loopback))));
        using var client = factory.CreateClient();

        await redis.StopAsync();
        using var response = await SendAsync(client, "198.51.100.30");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal(503, problem.GetProperty("status").GetInt32());
        Assert.True(problem.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task UntrustedForwardedForCannotCreateAnotherRateLimitBucket()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16").Build();
        await using var redis = new RedisBuilder().WithImage("redis:7").Build();
        await Task.WhenAll(postgres.StartAsync(), redis.StartAsync());
        var settings = Settings(postgres, redis, "10.0.0.0/8");
        using var factory = new IntegrationWebApplicationFactory(settings).WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<IStartupFilter>(new RemoteIpAddressStartupFilter(IPAddress.Parse("203.0.113.5")))));
        using var client = factory.CreateClient();

        for (var i = 0; i < 10; i++) Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, "198.51.100.20")).StatusCode);
        using var spoofed = await SendAsync(client, "198.51.100.21");
        Assert.Equal(HttpStatusCode.TooManyRequests, spoofed.StatusCode);
    }

    [Fact]
    public async Task InstanceHeaderIsControlledByConfiguration()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16").Build();
        await using var redis = new RedisBuilder().WithImage("redis:7").Build();
        await Task.WhenAll(postgres.StartAsync(), redis.StartAsync());
        var baseSettings = Settings(postgres, redis, "127.0.0.1/32,::1/128");
        var enabledSettings = new Dictionary<string, string?>(baseSettings) { ["EXPOSE_INSTANCE_ID"] = "true" };
        var disabledSettings = new Dictionary<string, string?>(baseSettings) { ["EXPOSE_INSTANCE_ID"] = "false" };
        using var enabledFactory = new IntegrationWebApplicationFactory(enabledSettings);
        using var disabledFactory = new IntegrationWebApplicationFactory(disabledSettings);
        using var enabledClient = enabledFactory.CreateClient();
        using var disabledClient = disabledFactory.CreateClient();

        using var enabledResponse = await enabledClient.GetAsync("/swagger/index.html");
        using var disabledResponse = await disabledClient.GetAsync("/swagger/index.html");

        Assert.Equal(HttpStatusCode.OK, enabledResponse.StatusCode);
        Assert.Equal(Environment.MachineName, enabledResponse.Headers.GetValues("X-Instance").Single());
        Assert.False(disabledResponse.Headers.Contains("X-Instance"));
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string forwardedFor)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assistant/trip-query")
        {
            Content = JsonContent.Create(new { message = "Quiero viajar a Huanta" })
        };
        request.Headers.TryAddWithoutValidation("X-Forwarded-For", forwardedFor);
        request.Headers.TryAddWithoutValidation("X-Forwarded-Proto", "https");
        return await client.SendAsync(request);
    }

    private static Dictionary<string, string?> Settings(PostgreSqlContainer postgres, RedisContainer redis, string trustedNetworks) => new()
    {
        ["POSTGRES_CONNECTION_STRING"] = postgres.GetConnectionString(),
        ["POSTGRES_HOST"] = postgres.Hostname,
        ["POSTGRES_PORT"] = postgres.GetMappedPublicPort(5432).ToString(),
        ["REDIS_HOST"] = redis.Hostname,
        ["REDIS_PORT"] = redis.GetMappedPublicPort(6379).ToString(),
        ["RABBITMQ_HOST"] = "127.0.0.1",
        ["RABBITMQ_PORT"] = "1",
        ["ASSISTANT_PROVIDER"] = "Fake",
        ["FORWARDED_TRUSTED_NETWORKS"] = trustedNetworks
    };

    private sealed class RemoteIpAddressStartupFilter(IPAddress remoteIpAddress) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, nextMiddleware) =>
            {
                context.Connection.RemoteIpAddress = remoteIpAddress;
                await nextMiddleware();
            });
            next(app);
        };
    }
}
