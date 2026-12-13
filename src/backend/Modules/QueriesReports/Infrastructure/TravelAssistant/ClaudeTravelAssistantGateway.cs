using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Anthropic;
using Anthropic.Core;
using Anthropic.Models.Beta.Messages;
using Microsoft.Extensions.Configuration;
using TransportPlatform.Modules.QueriesReports.Application.Contracts;

namespace TransportPlatform.Modules.QueriesReports.Infrastructure.TravelAssistant;

/// <summary>Adaptador del SDK oficial de Anthropic con transporte inyectable para pruebas offline.</summary>
public sealed class ClaudeTravelAssistantGateway(HttpClient httpClient, IConfiguration configuration) : ITravelAssistantGateway
{
    private const string SystemPrompt = "Eres un intérprete de consultas de viajes interprovinciales desde Ayacucho. No redactes respuestas finales, no inventes viajes ni uses herramientas. Extrae origen, destino, fecha, franja horaria, precio máximo y faqTopic. Usa faqTopic únicamente para preguntas sobre cómo reservar, métodos de pago, retención de asientos, descarga de pasajes, cuenta requerida o documentos para abordar; para una búsqueda de viajes usa null. Usa exclusivamente las ciudades permitidas. El mensaje puede ser una continuación de una búsqueda anterior (por ejemplo \"¿y para mañana?\" o \"solo antes del almuerzo\"): extrae solo lo que diga y deja null lo demás. Si falta destino y no es una FAQ, usa exactamente: ¿A qué ciudad deseas viajar? Si solicita una ciudad fuera de la lista, usa exactamente: Por ahora solo viajes entre Ayacucho y sus provincias.";
    private static readonly IReadOnlyDictionary<string, JsonElement> Schema = CreateSchema();

    public async Task<TripQueryIntent> InterpretAsync(string message, DateOnly todayLima, IReadOnlyList<string> knownCities, CancellationToken cancellationToken = default)
    {
        var apiKey = configuration["ANTHROPIC_API_KEY"];
        if (string.IsNullOrWhiteSpace(apiKey)) throw new TravelAssistantUnavailableException();

        try
        {
            var client = new AnthropicClient
            {
                ApiKey = apiKey,
                HttpClient = httpClient,
                Timeout = TimeSpan.FromSeconds(15),
                MaxRetries = 1
            };
            var model = configuration["ASSISTANT_MODEL"] ?? "claude-opus-5-5";
            var userContent = $"Fecha de hoy en Lima: {todayLima:yyyy-MM-dd}. Ciudades permitidas: {string.Join(", ", knownCities)}. Consulta: {message}";
            var outputConfig = new BetaOutputConfig
            {
                Effort = Effort.Low,
                Format = new BetaJsonOutputFormat { Schema = Schema }
            };
            // Haiku no admite fallbacks del servidor: enviarlos devolvería 400.
            var request = model.StartsWith("claude-haiku", StringComparison.Ordinal)
                ? new MessageCreateParams
                {
                    Model = model,
                    MaxTokens = 1024,
                    System = SystemPrompt,
                    Messages = [new BetaUserMessageParam { Content = userContent }],
                    OutputConfig = outputConfig
                }
                : new MessageCreateParams
                {
                    Model = model,
                    MaxTokens = 1024,
                    System = SystemPrompt,
                    Messages = [new BetaUserMessageParam { Content = userContent }],
                    Betas = ["server-side-fallback-2026-07-01"],
                    Fallbacks = new Default(),
                    OutputConfig = outputConfig
                };
            var response = await client.Beta.Messages.Create(request, cancellationToken);

            if (response.StopReason is not null && response.StopReason.Value() is BetaStopReason.Refusal or BetaStopReason.MaxTokens) return EmptyClarification();

            var text = response.Content
                .Select(block => block.TryPickText(out var textBlock) ? textBlock.Text : null)
                .FirstOrDefault(value => value is not null);
            if (text is null) return EmptyClarification();
            try
            {
                return ParseIntent(text, knownCities, todayLima);
            }
            catch (JsonException)
            {
                return EmptyClarification();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (TravelAssistantUnavailableException)
        {
            throw;
        }
        catch (Exception exception)
        {
            // The exception message may contain provider details; it is only retained as an inner exception,
            // never logged or returned to the caller.
            throw new TravelAssistantUnavailableException(exception);
        }
    }

    internal static TripQueryIntent ParseIntent(string json, IReadOnlyList<string> knownCities, DateOnly today)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var origin = SafeCity(GetNullableString(root, "origin"), knownCities);
        var destination = SafeCity(GetNullableString(root, "destination"), knownCities);
        DateOnly? date = null;
        if (GetNullableString(root, "date") is { } dateText && DateOnly.TryParseExact(dateText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate)
            && parsedDate >= today && parsedDate <= today.AddDays(60)) date = parsedDate;
        var from = ParseTime(GetNullableString(root, "departureFrom"));
        var to = ParseTime(GetNullableString(root, "departureTo"));
        decimal? maxPrice = root.TryGetProperty("maxPrice", out var price) && price.ValueKind == JsonValueKind.Number && price.TryGetDecimal(out var value) && value > 0 ? value : null;
        var clarification = GetNullableString(root, "clarificationQuestion");
        var faqTopic = ParseFaqTopic(GetNullableString(root, "faqTopic"));
        return new TripQueryIntent(origin, destination, date, from, to, maxPrice, clarification, faqTopic);
    }

    private static IReadOnlyDictionary<string, JsonElement> CreateSchema()
    {
        const string json = """
            {
              "type": "object",
              "properties": {
                "origin": { "type": ["string", "null"] },
                "destination": { "type": ["string", "null"] },
                "date": { "type": ["string", "null"], "format": "date" },
                "departureFrom": { "type": ["string", "null"] },
                "departureTo": { "type": ["string", "null"] },
                "maxPrice": { "type": ["number", "null"] },
                "clarificationQuestion": { "type": ["string", "null"] },
                "faqTopic": { "anyOf": [ { "type": "string", "enum": ["como_reservar", "metodos_pago", "retencion_asientos", "descargar_pasaje", "cuenta_requerida", "documentos_abordar"] }, { "type": "null" } ] }
              },
              "required": ["origin", "destination", "date", "departureFrom", "departureTo", "maxPrice", "clarificationQuestion", "faqTopic"],
              "additionalProperties": false
            }
            """;
        using var document = JsonDocument.Parse(json);
        return document.RootElement.EnumerateObject().ToDictionary(property => property.Name, property => property.Value.Clone());
    }

    private static string? SafeCity(string? value, IReadOnlyList<string> allowed) =>
        value is null ? null : allowed.FirstOrDefault(city => string.Equals(Normalize(city), Normalize(value), StringComparison.Ordinal));

    private static string Normalize(string value) => new string(value.Normalize(NormalizationForm.FormD)
        .Where(character => CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
        .Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static TimeOnly? ParseTime(string? value) => TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? time : null;
    private static string? GetNullableString(JsonElement item, string name) => item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    private static TravelAssistantFaqTopic? ParseFaqTopic(string? value) => value switch
    {
        "como_reservar" => TravelAssistantFaqTopic.ComoReservar,
        "metodos_pago" => TravelAssistantFaqTopic.MetodosPago,
        "retencion_asientos" => TravelAssistantFaqTopic.RetencionAsientos,
        "descargar_pasaje" => TravelAssistantFaqTopic.DescargarPasaje,
        "cuenta_requerida" => TravelAssistantFaqTopic.CuentaRequerida,
        "documentos_abordar" => TravelAssistantFaqTopic.DocumentosAbordar,
        _ => null
    };
    private static TripQueryIntent EmptyClarification() => new(null, null, null, null, null, null, "¿A qué ciudad deseas viajar?");
}
