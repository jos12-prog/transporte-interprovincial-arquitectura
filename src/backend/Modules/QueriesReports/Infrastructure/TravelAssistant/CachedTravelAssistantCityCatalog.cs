using Microsoft.Extensions.Caching.Memory;
using TransportPlatform.Modules.QueriesReports.Application.Contracts;
using TransportPlatform.Shared.Contracts.Modules;

namespace TransportPlatform.Modules.QueriesReports.Infrastructure.TravelAssistant;

internal sealed class CachedTravelAssistantCityCatalog(
    IMemoryCache memoryCache,
    ITransportSchedulingApi transportSchedulingApi) : ITravelAssistantCityCatalog
{
    private const string CacheKey = "travel-assistant:active-passenger-cities";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);
    private static readonly string[] PassengerCities =
    [
        "Ayacucho", "Huanta", "San Miguel", "Cangallo", "Vilcas Huamán", "Puquio", "Coracora", "Huancapi", "Querobamba"
    ];

    public async Task<IReadOnlyList<string>> GetAllowedCitiesAsync(CancellationToken cancellationToken = default)
    {
        var cities = await memoryCache.GetOrCreateAsync(CacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            var activeRouteCities = await transportSchedulingApi.GetActiveRouteCitiesAsync(cancellationToken);
            return PassengerCities.Where(city => activeRouteCities.Contains(city, StringComparer.OrdinalIgnoreCase)).ToArray();
        });
        return cities ?? Array.Empty<string>();
    }
}
