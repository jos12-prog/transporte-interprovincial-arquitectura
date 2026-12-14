using Microsoft.AspNetCore.Http;
using TransportPlatform.Host;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class InstanceIdentificationMiddlewareTests
{
    [Fact]
    public async Task AddsInstanceHeaderWhenEnabled()
    {
        var context = new DefaultHttpContext();
        var middleware = new InstanceIdentificationMiddleware(_ => Task.CompletedTask, enabled: true);

        await middleware.InvokeAsync(context);
        await context.Response.StartAsync();

        Assert.Equal(Environment.MachineName, context.Response.Headers["X-Instance"]);
    }

    [Fact]
    public async Task OmitsInstanceHeaderWhenDisabled()
    {
        var context = new DefaultHttpContext();
        var middleware = new InstanceIdentificationMiddleware(_ => Task.CompletedTask, enabled: false);

        await middleware.InvokeAsync(context);
        await context.Response.StartAsync();

        Assert.False(context.Response.Headers.ContainsKey("X-Instance"));
    }
}
