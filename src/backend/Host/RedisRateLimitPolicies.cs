using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using RedisRateLimiting;
using StackExchange.Redis;

namespace TransportPlatform.Host;

internal static class RedisRateLimitPolicies
{
    private static readonly IReadOnlyDictionary<string, int> PermitLimits = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["login-by-ip"] = 20,
        ["mercadopago-webhook"] = 30,
        ["assistant-by-ip"] = 10
    };

    public static string CreatePartitionKey(string policyName, string? clientIp) =>
        $"ratelimit:{policyName}:{(string.IsNullOrWhiteSpace(clientIp) ? "unknown" : clientIp)}";

    public static RateLimitPartition<string> CreatePartition(
        string policyName,
        string? clientIp,
        IConnectionMultiplexer connectionMultiplexer)
    {
        if (!PermitLimits.TryGetValue(policyName, out var permitLimit))
            throw new ArgumentOutOfRangeException(nameof(policyName), policyName, "Unknown rate limit policy.");

        var partitionKey = CreatePartitionKey(policyName, clientIp);
        return RedisRateLimitPartition.GetFixedWindowRateLimiter(
            partitionKey: partitionKey,
            factory: _ => new RedisFixedWindowRateLimiterOptions
            {
                ConnectionMultiplexerFactory = () => connectionMultiplexer,
                PermitLimit = permitLimit,
                Window = TimeSpan.FromMinutes(1)
            });
    }

    public static RateLimitPartition<string> CreatePartition(HttpContext context, string policyName) =>
        CreatePartition(
            policyName,
            context.Connection.RemoteIpAddress?.ToString(),
            context.RequestServices.GetRequiredService<IConnectionMultiplexer>());
}
