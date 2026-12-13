using TransportPlatform.Modules.QueriesReports.Application.Contracts;
using TransportPlatform.Modules.QueriesReports.Infrastructure.TravelAssistant;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class FakeTravelAssistantGatewayTests
{
    private static readonly IReadOnlyList<string> Cities = ["Ayacucho", "Huanta", "San Miguel", "Cangallo", "Vilcas Huamán", "Puquio", "Coracora", "Huancapi", "Querobamba"];
    private readonly FakeTravelAssistantGateway _gateway = new();
    private readonly DateOnly _today = new(2026, 12, 13);

    [Fact]
    public async Task FindsAccentedCityTomorrowAfternoonAndMaximumPrice()
    {
        var intent = await _gateway.InterpretAsync("Quiero viajar a Vilcas Huaman mañana por la tarde, máximo S/ 35", _today, Cities);
        Assert.Equal("Vilcas Huamán", intent.Destination);
        Assert.Equal(_today.AddDays(1), intent.Date);
        Assert.Equal(new TimeOnly(12, 0), intent.DepartureFrom);
        Assert.Equal(new TimeOnly(17, 59), intent.DepartureTo);
        Assert.Equal(35m, intent.MaxPrice);
    }

    [Fact]
    public async Task ResolvesNextWeekdayAndUnaccentedCity()
    {
        var intent = await _gateway.InterpretAsync("Viaje a Huancapi el lunes", _today, Cities);
        Assert.Equal("Huancapi", intent.Destination);
        Assert.Equal(new DateOnly(2026, 12, 14), intent.Date);
    }

    [Fact]
    public async Task AcceptsCompactPassengerExampleWithoutTravelVerb()
    {
        var intent = await _gateway.InterpretAsync("Mañana a Huanta en la tarde", _today, Cities);
        Assert.Equal("Huanta", intent.Destination);
        Assert.Equal(_today.AddDays(1), intent.Date);
        Assert.Equal(new TimeOnly(12, 0), intent.DepartureFrom);
    }

    [Fact]
    public async Task AsksForDestinationWhenAbsentOrMessageIsUnrelated()
    {
        var absent = await _gateway.InterpretAsync("Quiero viajar mañana", _today, Cities);
        var unrelated = await _gateway.InterpretAsync("¿Cuál es el clima?", _today, Cities);
        Assert.NotNull(absent.ClarificationQuestion);
        Assert.NotNull(unrelated.ClarificationQuestion);
    }

    [Fact]
    public async Task ReturnsUnsupportedDestinationForLima()
    {
        var intent = await _gateway.InterpretAsync("Quiero viajar a Lima", _today, Cities);
        Assert.Equal("Lima", intent.Destination);
    }

    [Theory]
    [InlineData("¿Para el miércoles hay viajes a Cangallo?", 2026, 12, 16)]
    [InlineData("para el dia miercoles hay para viajar a cangallo?", 2026, 12, 16)]
    [InlineData("El sábado a Puquio", 2026, 12, 19)]
    [InlineData("el sabado a puquio", 2026, 12, 19)]
    public async Task InterpretsWeekdaysWithAndWithoutAccents(string message, int year, int month, int day)
    {
        var intent = await _gateway.InterpretAsync(message, _today, Cities);

        Assert.Equal(new DateOnly(year, month, day), intent.Date);
    }

    [Theory]
    [InlineData("cnagallo")]
    [InlineData("canglllo")]
    public async Task CorrectsUniqueCityTypoInMessage(string misspelledCity)
    {
        var intent = await _gateway.InterpretAsync($"Quiero viajar a {misspelledCity} mañana", _today, Cities);
        Assert.Equal("Cangallo", intent.Destination);
        Assert.Equal(_today.AddDays(1), intent.Date);
        Assert.Null(intent.ClarificationQuestion);
    }

    [Fact]
    public async Task AmbiguousCityTypoAsksForClarification()
    {
        var intent = await _gateway.InterpretAsync("Quiero viajar a huanap mañana", _today, Cities);
        Assert.Null(intent.Destination);
        Assert.Contains("Huanta", intent.ClarificationQuestion);
        Assert.Contains("Huancapi", intent.ClarificationQuestion);
    }

    [Fact]
    public async Task ParsesDateOnlyContinuationWithoutDestination()
    {
        var intent = await _gateway.InterpretAsync("¿Y para mañana?", _today, Cities);
        Assert.Null(intent.Destination);
        Assert.Equal(_today.AddDays(1), intent.Date);
        Assert.NotNull(intent.ClarificationQuestion);
    }

    [Theory]
    [InlineData("¿Cómo hago la reserva?", TravelAssistantFaqTopic.ComoReservar)]
    [InlineData("¿Aceptan Yape o tarjeta?", TravelAssistantFaqTopic.MetodosPago)]
    [InlineData("¿Cuánto tiempo quedan retenidos los asientos?", TravelAssistantFaqTopic.RetencionAsientos)]
    [InlineData("¿Cómo descargar el PDF con QR?", TravelAssistantFaqTopic.DescargarPasaje)]
    [InlineData("¿Necesito registrarme?", TravelAssistantFaqTopic.CuentaRequerida)]
    [InlineData("¿Qué documento debo presentar para abordar?", TravelAssistantFaqTopic.DocumentosAbordar)]
    public async Task DetectsFrequentlyAskedQuestionTopicsWithoutAccents(string message, TravelAssistantFaqTopic expected)
    {
        var intent = await _gateway.InterpretAsync(message, _today, Cities);
        Assert.Equal(expected, intent.FaqTopic);
        Assert.Null(intent.Destination);
    }
}
