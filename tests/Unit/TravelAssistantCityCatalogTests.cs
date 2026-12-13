using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TransportPlatform.Modules.QueriesReports.Application.Contracts;
using TransportPlatform.Modules.QueriesReports.Infrastructure;
using TransportPlatform.Modules.QueriesReports.Infrastructure.TravelAssistant;
using TransportPlatform.Shared.Contracts.Modules;
using TransportPlatform.Shared.Contracts.Trips;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class TravelAssistantCityCatalogTests
{
    [Fact]
    public void DevelopmentRegistrationUsesOfflineFakeProviderWithoutApiKey()
    {
        var services = new ServiceCollection();
        services.AddQueriesReportsInfrastructure(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ASSISTANT_PROVIDER"] = "Fake"
        }).Build());
        using var provider = services.BuildServiceProvider();
        Assert.IsType<FakeTravelAssistantGateway>(provider.GetRequiredService<ITravelAssistantGateway>());
    }

    [Fact]
    public async Task CatalogIntersectsActiveRouteCitiesWithPassengerCatalogAndCachesForSubsequentCalls()
    {
        var scheduling = new FakeTransportSchedulingApi(["Ayacucho", "Huanta", "Lima", "Huanta"]);
        var services = new ServiceCollection();
        services.AddQueriesReportsInfrastructure(new ConfigurationBuilder().Build());
        services.AddScoped<ITransportSchedulingApi>(_ => scheduling);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<ITravelAssistantCityCatalog>();

        var first = await catalog.GetAllowedCitiesAsync();
        var second = await catalog.GetAllowedCitiesAsync();

        Assert.Equal(new[] { "Ayacucho", "Huanta" }, first);
        Assert.Equal(first, second);
        Assert.Equal(1, scheduling.CallCount);
    }

    private sealed class FakeTransportSchedulingApi(IReadOnlyList<string> cities) : ITransportSchedulingApi
    {
        public int CallCount { get; private set; }

        public Task<IReadOnlyList<string>> GetActiveRouteCitiesAsync(CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(cities);
        }

        public Task<OnlineTripPaymentDetails?> GetOnlineTripPaymentDetailsAsync(Guid tripId, CancellationToken cancellationToken = default) =>
            Task.FromResult<OnlineTripPaymentDetails?>(null);

        public Task<IReadOnlyList<ScheduledTripSummary>> SearchTripsAsync(TripSearchCriteria criteria, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ScheduledTripSummary>>([]);

        public Task<SeatLayoutDto?> GetSeatLayoutAsync(Guid tripId, CancellationToken cancellationToken = default) =>
            Task.FromResult<SeatLayoutDto?>(null);
    }
}
