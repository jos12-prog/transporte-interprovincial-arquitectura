using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using TransportPlatform.Host;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class RedisRateLimitFailureMiddlewareTests
{
    [Fact]
    public async Task RedisFailureOnRateLimitedEndpointReturnsProblemDetails503()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddProblemDetails();
        using var provider = services.BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = provider };
        context.SetEndpoint(new Endpoint(
            _ => Task.CompletedTask,
            new EndpointMetadataCollection(new EnableRateLimitingAttribute("assistant-by-ip")),
            "assistant"));
        await using var body = new MemoryStream();
        context.Response.Body = body;

        var middleware = new RedisRateLimitFailureMiddleware(
            _ => throw new RedisConnectionException(ConnectionFailureType.UnableToConnect, "Redis unavailable"),
            provider.GetRequiredService<ILogger<RedisRateLimitFailureMiddleware>>());

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
        Assert.Equal("application/problem+json", context.Response.ContentType);
        body.Position = 0;
        using var json = await JsonDocument.ParseAsync(body);
        Assert.Equal(503, json.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("El servicio de control de solicitudes no está disponible temporalmente.", json.RootElement.GetProperty("title").GetString());
        Assert.True(json.RootElement.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task RedisFailureOnUnrelatedEndpointIsNotConverted()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddProblemDetails();
        using var provider = services.BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = provider };
        context.SetEndpoint(new Endpoint(_ => Task.CompletedTask, EndpointMetadataCollection.Empty, "unlimited"));

        var middleware = new RedisRateLimitFailureMiddleware(
            _ => throw new RedisConnectionException(ConnectionFailureType.UnableToConnect, "Redis unavailable"),
            provider.GetRequiredService<ILogger<RedisRateLimitFailureMiddleware>>());

        await Assert.ThrowsAsync<RedisConnectionException>(() => middleware.InvokeAsync(context));
    }
}
