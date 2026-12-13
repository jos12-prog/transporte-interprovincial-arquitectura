using TransportPlatform.Modules.QueriesReports.Application.Contracts;
using TransportPlatform.Modules.QueriesReports.Application.UseCases;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class AskTravelAssistantUseCaseTests
{
    private static readonly DateOnly Today = new(2026, 12, 13);
    private static readonly IReadOnlyList<string> Cities =
        ["Ayacucho", "Huanta", "San Miguel", "Cangallo", "Vilcas Huamán", "Puquio", "Coracora", "Huancapi", "Querobamba"];

    [Fact]
    public async Task UsesDefaultsNormalizesAccentPassesFiltersAndReturnsFiveEarliestTrips()
    {
        var search = new FakeSearchTripsUseCase(Enumerable.Range(0, 8)
            .Select(index => Trip(8 - index, index)).ToArray());
        var gateway = new FakeGateway(new TripQueryIntent(null, "Vilcas Huaman", null,
            new TimeOnly(12, 0), new TimeOnly(17, 59), 20m, null));
        var useCase = CreateUseCase(gateway, search);

        var result = await useCase.ExecuteAsync("Quiero ir a Vilcas Huamán por la tarde, máximo 20 soles");

        Assert.Equal(5, result.Trips.Count);
        Assert.Equal(search.ResultIds.Reverse().Take(5), result.Trips.Select(trip => trip.TripId));
        Assert.Equal("Ayacucho", result.Interpretation.Origin);
        Assert.Equal("Vilcas Huamán", result.Interpretation.Destination);
        Assert.Equal(Today, result.Interpretation.Date);
        Assert.Equal(Today, search.Request!.ServiceDate);
        Assert.Equal(new TimeOnly(12, 0), search.Request.DepartureFrom);
        Assert.Equal(20m, search.Request.MaximumPrice);
        Assert.Contains("para el dom 13 dic por la tarde", result.Reply);
    }

    [Fact]
    public async Task MissingDestinationReturnsClarificationWithoutSearching()
    {
        var search = new FakeSearchTripsUseCase([]);
        var result = await CreateUseCase(new FakeGateway(new TripQueryIntent(null, null, null, null, null, null, null)), search)
            .ExecuteAsync("Quiero viajar mañana");

        Assert.Equal("¿A qué ciudad deseas viajar?", result.ClarificationQuestion);
        Assert.Empty(result.Trips);
        Assert.Null(search.Request);
    }

    [Fact]
    public async Task DestinationOutsideAllowedCatalogReturnsFixedClarification()
    {
        var search = new FakeSearchTripsUseCase([]);
        var result = await CreateUseCase(new FakeGateway(new TripQueryIntent(null, "Lima", Today, null, null, null, null)), search)
            .ExecuteAsync("Quiero viajar a Lima mañana");

        Assert.Equal("Por ahora solo viajes entre Ayacucho y sus provincias.", result.Reply);
        Assert.Empty(result.Trips);
        Assert.Null(search.Request);
    }

    [Fact]
    public async Task NewMessageCompletesMissingFiltersFromValidatedContext()
    {
        var search = new FakeSearchTripsUseCase(request => request.ServiceDate == Today.AddDays(1) ? [Trip(8, 1)] : []);
        var gateway = new FakeGateway(new TripQueryIntent(null, null, Today.AddDays(1), null, null, null, "¿A qué ciudad deseas viajar?"));
        var context = new TripQueryIntent("Ayacucho", "Cangallo", Today, new TimeOnly(12, 0), new TimeOnly(17, 59), 30m, null);

        var result = await CreateUseCase(gateway, search).ExecuteAsync("¿Y para mañana?", context);

        Assert.Equal("Cangallo", result.Interpretation.Destination);
        Assert.Equal(Today.AddDays(1), result.Interpretation.Date);
        Assert.Equal(new TimeOnly(12, 0), search.Request!.DepartureFrom);
        Assert.Equal(30m, search.Request.MaximumPrice);
        Assert.Equal("Cangallo", search.Request.Destination);
    }

    [Fact]
    public async Task InvalidContextCityIsDiscardedAndCannotAuthorizeAnUnsupportedSearch()
    {
        var search = new FakeSearchTripsUseCase([]);
        var context = new TripQueryIntent("Ayacucho", "Lima", Today, null, null, null, null);
        var result = await CreateUseCase(new FakeGateway(new TripQueryIntent(null, null, Today.AddDays(1), null, null, null, "¿A qué ciudad deseas viajar?")), search)
            .ExecuteAsync("¿Y para mañana?", context);

        Assert.Equal("¿A qué ciudad deseas viajar?", result.ClarificationQuestion);
        Assert.Null(search.Request);
    }

    [Fact]
    public async Task AmbiguousNewCityDoesNotFallBackToThePreviousDestination()
    {
        var search = new FakeSearchTripsUseCase([]);
        var context = new TripQueryIntent("Ayacucho", "Cangallo", Today, null, null, null, null);
        var gateway = new FakeGateway(new TripQueryIntent(null, null, Today.AddDays(1), null, null, null, "¿Qué ciudad quisiste decir: Huanta o Huancapi?"));

        var result = await CreateUseCase(gateway, search).ExecuteAsync("¿Y a huanap mañana?", context);

        Assert.Contains("Huanta", result.ClarificationQuestion);
        Assert.Contains("Huancapi", result.ClarificationQuestion);
        Assert.Null(search.Request);
    }

    [Fact]
    public async Task CorrectsUniqueTypoFromAnyProviderOutputAndAsksWhenItIsAmbiguous()
    {
        var typo = await CreateUseCase(new FakeGateway(new TripQueryIntent(null, "cnagallo", Today, null, null, null, null)), new FakeSearchTripsUseCase([]))
            .ExecuteAsync("Quiero viajar a cnagallo");
        var ambiguous = await CreateUseCase(new FakeGateway(new TripQueryIntent(null, "huanap", Today, null, null, null, null)), new FakeSearchTripsUseCase([]))
            .ExecuteAsync("Quiero viajar a huanap");

        Assert.Equal("Cangallo", typo.Interpretation.Destination);
        Assert.Contains("Huanta", ambiguous.ClarificationQuestion);
        Assert.Contains("Huancapi", ambiguous.ClarificationQuestion);
    }

    [Fact]
    public async Task SearchesNextSevenDaysAndReportsTheFirstDateWithTrips()
    {
        var tomorrow = Today.AddDays(1);
        var search = new FakeSearchTripsUseCase(request => request.ServiceDate == tomorrow ? [Trip(8, 1)] : []);
        var result = await CreateUseCase(new FakeGateway(new TripQueryIntent(null, "Cangallo", Today, null, null, null, null)), search)
            .ExecuteAsync("Quiero viajar hoy a Cangallo");

        Assert.Equal("No hay viajes de Ayacucho a Cangallo el dom 13 dic. La próxima salida es el lun 14 dic.", result.Reply);
        Assert.Single(result.Trips);
        Assert.Equal(new[] { Today, tomorrow }, search.Requests.Select(request => request.ServiceDate!.Value));
    }

    [Fact]
    public async Task AnswersFaqWithFixedBackendTextWithoutSearchingTrips()
    {
        var search = new FakeSearchTripsUseCase([]);
        var intent = new TripQueryIntent(null, null, null, null, null, null, null, TravelAssistantFaqTopic.MetodosPago);
        var result = await CreateUseCase(new FakeGateway(intent), search).ExecuteAsync("¿Aceptan Yape?");

        Assert.Equal("Por ahora se paga con tarjeta de crédito o débito mediante Mercado Pago. En la agencia también puedes pagar en ventanilla.", result.Reply);
        Assert.Equal(TravelAssistantFaqTopic.MetodosPago, result.Interpretation.FaqTopic);
        Assert.Empty(result.Trips);
        Assert.Null(search.Request);
    }

    [Fact]
    public async Task AnswersOutsideTopicsWithFixedGeneralHelpWithoutSearching()
    {
        var search = new FakeSearchTripsUseCase([]);
        var gateway = new FakeGateway(new TripQueryIntent(null, null, null, null, null, null, "Aclaración generada por proveedor"));
        var result = await CreateUseCase(gateway, search).ExecuteAsync("¿Cuál es el clima?");

        Assert.Equal("Puedo ayudarte a buscar viajes y con dudas sobre reservas, pagos y pasajes.", result.Reply);
        Assert.Empty(result.Trips);
        Assert.Null(search.Request);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(61)]
    public async Task DatesOutsideSupportedHorizonAskForClarification(int daysFromToday)
    {
        var search = new FakeSearchTripsUseCase([]);
        var result = await CreateUseCase(new FakeGateway(new TripQueryIntent(null, "Huanta", Today.AddDays(daysFromToday), null, null, null, null)), search)
            .ExecuteAsync("Quiero viajar a Huanta pronto");

        Assert.Contains("fecha futura", result.ClarificationQuestion);
        Assert.Null(search.Request);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ab")]
    public async Task RejectsMessagesShorterThanThreeCharacters(string? message)
    {
        var useCase = CreateUseCase(new FakeGateway(new TripQueryIntent(null, null, null, null, null, null, null)), new FakeSearchTripsUseCase([]));
        await Assert.ThrowsAsync<AskTravelAssistantValidationException>(() => useCase.ExecuteAsync(message));
    }

    [Fact]
    public async Task RejectsMessagesLongerThanThreeHundredCharacters()
    {
        var useCase = CreateUseCase(new FakeGateway(new TripQueryIntent(null, null, null, null, null, null, null)), new FakeSearchTripsUseCase([]));
        await Assert.ThrowsAsync<AskTravelAssistantValidationException>(() => useCase.ExecuteAsync(new string('x', 301)));
    }

    private static AskTravelAssistantUseCase CreateUseCase(FakeGateway gateway, FakeSearchTripsUseCase search) =>
        new(gateway, new FakeCityCatalog(Cities), search, new FrozenTimeProvider(new DateTimeOffset(2026, 12, 13, 17, 0, 0, TimeSpan.Zero)));

    private static TripSearchResult Trip(int minute, int index) => new(
        Guid.NewGuid(), Guid.NewGuid(), "Andes Express", Guid.NewGuid(), "Terminal Huanta", "Huanta",
        "Ayacucho", "Huanta", new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero).AddMinutes(minute),
        new DateTimeOffset(2026, 12, 14, 11, 0, 0, TimeSpan.Zero), "Toyota Avanza", 20m, "PEN", 4,
        $"Van {index}");

    private sealed class FakeGateway(TripQueryIntent intent) : ITravelAssistantGateway
    {
        public Task<TripQueryIntent> InterpretAsync(string message, DateOnly todayLima, IReadOnlyList<string> knownCities, CancellationToken cancellationToken = default) =>
            Task.FromResult(intent);
    }

    private sealed class FakeCityCatalog(IReadOnlyList<string> cities) : ITravelAssistantCityCatalog
    {
        public Task<IReadOnlyList<string>> GetAllowedCitiesAsync(CancellationToken cancellationToken = default) => Task.FromResult(cities);
    }

    private sealed class FakeSearchTripsUseCase : ISearchTripsUseCase
    {
        private readonly Func<SearchTripsRequest, IReadOnlyList<TripSearchResult>> _search;
        public FakeSearchTripsUseCase(IReadOnlyList<TripSearchResult> trips) : this(_ => trips) { }
        public FakeSearchTripsUseCase(Func<SearchTripsRequest, IReadOnlyList<TripSearchResult>> search) => _search = search;
        public List<SearchTripsRequest> Requests { get; } = [];
        public SearchTripsRequest? Request => Requests.LastOrDefault();
        public IReadOnlyList<Guid> ResultIds => Request is null ? [] : _search(Request).Select(trip => trip.TripId).ToArray();

        public Task<TripSearchExecutionResult> ExecuteAsync(SearchTripsRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult(new TripSearchExecutionResult(_search(request), false));
        }
    }

    private sealed class FrozenTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
