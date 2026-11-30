namespace TransportPlatform.Shared.Contracts.Health;

public interface IBackgroundWorkerHealthRegistry
{
    void Beat(string workerName, DateTimeOffset? atUtc = null);
    bool IsRecent(string workerName, DateTimeOffset nowUtc, TimeSpan maximumAge);
}
