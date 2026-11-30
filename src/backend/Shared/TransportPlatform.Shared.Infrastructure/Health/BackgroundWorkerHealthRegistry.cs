using System.Collections.Concurrent;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using TransportPlatform.Shared.Contracts.Health;

namespace TransportPlatform.Shared.Infrastructure.Health;

public sealed class BackgroundWorkerHealthRegistry : IBackgroundWorkerHealthRegistry
{
    private readonly ConcurrentDictionary<string, DateTimeOffset> _heartbeats = new(StringComparer.Ordinal);
    public void Beat(string workerName, DateTimeOffset? atUtc = null) => _heartbeats[workerName] = (atUtc ?? DateTimeOffset.UtcNow).ToUniversalTime();
    public bool IsRecent(string workerName, DateTimeOffset nowUtc, TimeSpan maximumAge) =>
        _heartbeats.TryGetValue(workerName, out var value) && nowUtc - value <= maximumAge;
}

public sealed class NotificationWorkersHealthCheck(BackgroundWorkerHealthRegistry registry) : IHealthCheck
{
    private static readonly string[] RequiredWorkers = ["outbox-dispatcher", "whatsapp-consumer"];
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        return Task.FromResult(RequiredWorkers.All(worker => registry.IsRecent(worker, now, TimeSpan.FromSeconds(30)))
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy());
    }
}
