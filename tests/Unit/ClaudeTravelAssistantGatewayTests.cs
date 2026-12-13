using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using TransportPlatform.Modules.QueriesReports.Application.Contracts;
using TransportPlatform.Modules.QueriesReports.Infrastructure.TravelAssistant;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class ClaudeTravelAssistantGatewayTests
{
    private static readonly DateOnly Today = new(2026, 12, 13);
    private static readonly string[] Cities = ["Ayacucho", "Huanta"];

    [Fact]
    public async Task ParsesValidResponseAndIgnoresThinkingUnknownOrInvalidFields()
    {
        var handler = new StubHandler(Response("""{"origin":"Ayacucho","destination":"huanta","date":"2026-12-14","departureFrom":"08:30","departureTo":"bad","maxPrice":25,"clarificationQuestion":null,"faqTopic":null,"unknown":"ignored"}""", thinking: true));
        var intent = await CreateGateway(handler).InterpretAsync("viajar a Huanta", Today, Cities);

        Assert.Equal("Ayacucho", intent.Origin);
        Assert.Equal("Huanta", intent.Destination);
        Assert.Equal(Today.AddDays(1), intent.Date);
        Assert.Equal(new TimeOnly(8, 30), intent.DepartureFrom);
        Assert.Null(intent.DepartureTo);
        Assert.Equal(25m, intent.MaxPrice);
        Assert.Null(intent.FaqTopic);
    }

    [Fact]
    public async Task SendsFallbackEffortAndBetaThroughTheSdkWithoutNetwork()
    {
        var handler = new StubHandler(Response("{}"));
        await CreateGateway(handler).InterpretAsync("viajar a Huanta", Today, Cities);

        using var request = JsonDocument.Parse(handler.RequestBody!);
        var root = request.RootElement;
        Assert.Equal("default", root.GetProperty("fallbacks").GetString());
        Assert.Equal("low", root.GetProperty("output_config").GetProperty("effort").GetString());
        Assert.Contains("anthropic-beta", handler.RequestHeaders);
        Assert.Contains("server-side-fallback-2026-07-01", handler.BetaHeader);
        Assert.DoesNotContain("structured-outputs", handler.BetaHeader);
        var faqValues = root.GetProperty("output_config").GetProperty("format").GetProperty("schema")
            .GetProperty("properties").GetProperty("faqTopic").GetProperty("anyOf")[0].GetProperty("enum").EnumerateArray()
            .Select(value => value.GetString()).ToArray();
        Assert.Equal(new[] { "como_reservar", "metodos_pago", "retencion_asientos", "descargar_pasaje", "cuenta_requerida", "documentos_abordar" }, faqValues);
    }

    [Fact]
    public async Task HaikuOmitsServerSideFallbacks()
    {
        var handler = new StubHandler(Response("{}"));
        await CreateGateway(handler, "claude-haiku-5-5").InterpretAsync("viajar a Huanta", Today, Cities);

        using var request = JsonDocument.Parse(handler.RequestBody!);
        Assert.Equal("claude-haiku-5-5", request.RootElement.GetProperty("model").GetString());
        Assert.False(request.RootElement.TryGetProperty("fallbacks", out _));
        Assert.DoesNotContain("server-side-fallback-2026-07-01", handler.BetaHeader);
    }

    [Fact]
    public async Task ParsesFaqTopicFromTheStrictStructuredResponse()
    {
        var intent = await CreateGateway(new StubHandler(Response("""{"origin":null,"destination":null,"date":null,"departureFrom":null,"departureTo":null,"maxPrice":null,"clarificationQuestion":null,"faqTopic":"retencion_asientos"}""")))
            .InterpretAsync("¿Cuánto tiempo retienen los asientos?", Today, Cities);
        Assert.Equal(TravelAssistantFaqTopic.RetencionAsientos, intent.FaqTopic);
    }

    [Fact]
    public async Task UnknownCityAndOutOfRangeDateAreDiscarded()
    {
        var gateway = CreateGateway(new StubHandler(Response("""{"origin":"Cusco","destination":"Lima","date":"2027-03-01","departureFrom":"25:90","departureTo":null,"maxPrice":-1,"clarificationQuestion":null,"faqTopic":null}""")));
        var intent = await gateway.InterpretAsync("viajar fuera", Today, Cities);
        Assert.Null(intent.Origin);
        Assert.Null(intent.Destination);
        Assert.Null(intent.Date);
        Assert.Null(intent.DepartureFrom);
        Assert.Null(intent.MaxPrice);
    }

    [Fact]
    public async Task InvalidStructuredTextReturnsClarificationInsteadOfExposingParserError()
    {
        var intent = await CreateGateway(new StubHandler(Response("Esto no es JSON"))).InterpretAsync("quiero viajar", Today, Cities);
        Assert.NotNull(intent.ClarificationQuestion);
    }

    [Theory]
    [InlineData("refusal")]
    [InlineData("max_tokens")]
    public async Task RefusalAndTokenLimitReturnClarification(string stopReason)
    {
        var intent = await CreateGateway(new StubHandler(Response("{}", stopReason))).InterpretAsync("viajar", Today, Cities);
        Assert.NotNull(intent.ClarificationQuestion);
    }

    [Fact]
    public async Task ServerErrorIsConvertedToUnavailable()
    {
        var handler = new StubHandler("{\"type\":\"error\",\"error\":{\"type\":\"api_error\",\"message\":\"safe test error\"}}", HttpStatusCode.InternalServerError);
        await Assert.ThrowsAsync<TravelAssistantUnavailableException>(() => CreateGateway(handler).InterpretAsync("viajar", Today, Cities));
        Assert.Equal(2, handler.CallCount); // SDK MaxRetries = 1.
    }

    [Fact]
    public async Task MissingApiKeyFailsClosedAsUnavailable()
    {
        using var client = new HttpClient(new StubHandler(Response("{}")));
        var gateway = new ClaudeTravelAssistantGateway(client, new ConfigurationBuilder().Build());
        await Assert.ThrowsAsync<TravelAssistantUnavailableException>(() => gateway.InterpretAsync("viajar", Today, Cities));
    }

    private static ClaudeTravelAssistantGateway CreateGateway(StubHandler handler, string? model = null)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["ANTHROPIC_API_KEY"] = "unit-test-key", ["ASSISTANT_MODEL"] = model }).Build();
        return new ClaudeTravelAssistantGateway(new HttpClient(handler), config);
    }

    private static string Response(string json, string stopReason = "end_turn", bool thinking = false)
    {
        var content = thinking
            ? $"[{{\"type\":\"thinking\",\"thinking\":\"razonamiento ignorado\",\"signature\":\"test-signature\"}},{{\"type\":\"text\",\"text\":{JsonSerializer.Serialize(json)}}}]"
            : $"[{{\"type\":\"text\",\"text\":{JsonSerializer.Serialize(json)}}}]";
        return $"{{\"id\":\"msg_test\",\"type\":\"message\",\"role\":\"assistant\",\"model\":\"claude-opus-5-5\",\"content\":{content},\"stop_reason\":{JsonSerializer.Serialize(stopReason)},\"stop_sequence\":null,\"usage\":{{\"input_tokens\":1,\"output_tokens\":1}}}}";
    }

    private sealed class StubHandler(string responseBody, HttpStatusCode statusCode = HttpStatusCode.OK) : HttpMessageHandler
    {
        public string[] RequestHeaders { get; private set; } = [];
        public string RequestBody { get; private set; } = string.Empty;
        public string BetaHeader { get; private set; } = string.Empty;
        public int CallCount { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            RequestHeaders = request.Headers.Select(header => header.Key.ToLowerInvariant()).ToArray();
            BetaHeader = request.Headers.TryGetValues("anthropic-beta", out var values) ? string.Join(",", values) : string.Empty;
            RequestBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(responseBody, Encoding.UTF8, "application/json")
            };
        }
    }
}
