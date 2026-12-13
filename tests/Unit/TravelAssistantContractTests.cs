using TransportPlatform.Modules.QueriesReports.Application.Contracts;
using TransportPlatform.Modules.QueriesReports.Application.UseCases;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class TravelAssistantContractTests
{
    [Fact]
    public void IntentCarriesOptionalSearchFiltersAndClarification()
    {
        var intent = new TripQueryIntent("Ayacucho", "Huanta", new DateOnly(2026, 12, 14),
            new TimeOnly(12, 0), new TimeOnly(17, 59), 20m, null);

        Assert.Equal("Huanta", intent.Destination);
        Assert.Equal(20m, intent.MaxPrice);
        Assert.Null(intent.ClarificationQuestion);
    }

    [Fact]
    public void ProviderExceptionDoesNotExposeProviderDetailsAsItsMessage()
    {
        var exception = new TravelAssistantUnavailableException(new InvalidOperationException("sensitive-provider-response"));

        Assert.Equal("Travel assistant provider is unavailable.", exception.Message);
        Assert.Equal("sensitive-provider-response", exception.InnerException!.Message);
    }
}
