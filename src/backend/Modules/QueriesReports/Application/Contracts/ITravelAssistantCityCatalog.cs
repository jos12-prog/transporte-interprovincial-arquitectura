namespace TransportPlatform.Modules.QueriesReports.Application.Contracts;

public interface ITravelAssistantCityCatalog
{
    Task<IReadOnlyList<string>> GetAllowedCitiesAsync(CancellationToken cancellationToken = default);
}
