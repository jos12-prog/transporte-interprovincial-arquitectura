namespace TransportPlatform.Host;

internal sealed class InstanceIdentificationMiddleware(RequestDelegate next, bool enabled)
{
    public Task InvokeAsync(HttpContext context)
    {
        if (enabled) context.Response.Headers["X-Instance"] = Environment.MachineName;

        return next(context);
    }
}
