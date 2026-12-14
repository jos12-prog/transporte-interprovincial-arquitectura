using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics;
using StackExchange.Redis;

namespace TransportPlatform.Host;

internal sealed class RedisRateLimitFailureMiddleware(RequestDelegate next, ILogger<RedisRateLimitFailureMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var policy = context.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName;
        var isRedisRateLimitedEndpoint = policy is "login-by-ip" or "mercadopago-webhook" or "assistant-by-ip";

        try
        {
            await next(context);
        }
        catch (RedisException exception) when (isRedisRateLimitedEndpoint && !context.Response.HasStarted)
        {
            logger.LogWarning(exception, "Redis rate limiting is unavailable for policy {PolicyName}.", policy);
            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            context.Response.ContentType = "application/problem+json";

            var problemDetailsService = context.RequestServices.GetRequiredService<IProblemDetailsService>();
            var problemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "El servicio de control de solicitudes no está disponible temporalmente."
            };
            problemDetails.Extensions["traceId"] = context.TraceIdentifier;
            await problemDetailsService.WriteAsync(new ProblemDetailsContext
            {
                HttpContext = context,
                ProblemDetails = problemDetails
            });
        }
    }
}
