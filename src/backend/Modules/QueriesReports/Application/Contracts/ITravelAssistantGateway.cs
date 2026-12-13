namespace TransportPlatform.Modules.QueriesReports.Application.Contracts;

public interface ITravelAssistantGateway
{
    Task<TripQueryIntent> InterpretAsync(
        string message,
        DateOnly todayLima,
        IReadOnlyList<string> knownCities,
        CancellationToken cancellationToken = default);
}
