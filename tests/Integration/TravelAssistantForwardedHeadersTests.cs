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
        using var client = factory.CreateClient();

        for (var i = 0; i < 10; i++) Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, "198.51.100.10")).StatusCode);
        for (var i = 0; i < 10; i++) Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, "198.51.100.11")).StatusCode);
        using var limited = await SendAsync(client, "198.51.100.10");
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.Contains("Retry-After"));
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
