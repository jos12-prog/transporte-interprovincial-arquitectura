using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using TransportPlatform.Modules.QueriesReports.Application.Contracts;
using TransportPlatform.Modules.QueriesReports.Application.UseCases;

namespace TransportPlatform.Modules.QueriesReports.Infrastructure.TravelAssistant;

/// <summary>Deterministic, offline interpreter used by development and automated tests.</summary>
public sealed class FakeTravelAssistantGateway : ITravelAssistantGateway
{
    // Sin tildes: se comparan contra el texto ya normalizado (sin tildes ni mayúsculas).
    private static readonly string[] Weekdays = ["domingo", "lunes", "martes", "miercoles", "jueves", "viernes", "sabado"];

    public Task<TripQueryIntent> InterpretAsync(string message, DateOnly todayLima, IReadOnlyList<string> knownCities, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var normalized = Normalize(message);
        var cityScan = TravelAssistantCityMatcher.FindMentions(message, knownCities);
        var mentions = cityScan.Mentions.OrderBy(mention => mention.WordIndex).ToArray();
        var hasKnownDestination = mentions.Any(mention => TravelAssistantCityMatcher.Normalize(mention.City) != "ayacucho");
        var clearlyUnrelated = new[] { "clima", "restaurante", "hotel", "historia" }.Any(normalized.Contains);
        var date = ParseDate(normalized, todayLima);
        var (from, to) = ParseTimeRange(normalized);
        var maxPrice = ParseMaximumPrice(normalized);
        var faqTopic = normalized.Contains("clima", StringComparison.Ordinal) ? null : DetectFaqTopic(normalized);
        var mentionsTravel = new[] { "viaj", "viaje", "ir a", "salida", "bus", "pasaje", "ruta" }.Any(normalized.Contains)
            || hasKnownDestination || date.HasValue || from.HasValue || to.HasValue || maxPrice.HasValue || faqTopic.HasValue;
        if (!mentionsTravel)
            return Task.FromResult(new TripQueryIntent(null, null, null, null, null, null, "¿A qué ciudad deseas viajar?"));

        var destinationMention = mentions.LastOrDefault(mention => TravelAssistantCityMatcher.Normalize(mention.City) != "ayacucho");
        var destination = destinationMention?.City;
        if (destination is null && ContainsCity(normalized, "lima")) destination = "Lima";
        if (destination is null)
        {
            var clarification = cityScan.AmbiguousCities.Count > 0
                ? $"¿Qué ciudad quisiste decir: {string.Join(" o ", cityScan.AmbiguousCities)}?"
                : "¿A qué ciudad deseas viajar?";
            return Task.FromResult(new TripQueryIntent(null, null, date, from, to, maxPrice, clarification, faqTopic));
        }

        var origin = mentions.FirstOrDefault(mention => destinationMention is not null && mention.WordIndex < destinationMention.WordIndex
            && TravelAssistantCityMatcher.Normalize(mention.City) != TravelAssistantCityMatcher.Normalize(destination))?.City;
        var asksClarification = clearlyUnrelated || (cityScan.AmbiguousCities.Count > 0 && destinationMention is null);

        return Task.FromResult(new TripQueryIntent(origin, destination, date, from, to, maxPrice,
            asksClarification ? "¿Qué ciudad quisiste decir?" : null, faqTopic));
    }

    private static TravelAssistantFaqTopic? DetectFaqTopic(string text)
    {
        if (ContainsAny(text, "como reservo", "como reservar", "reservar", "reserva", "comprar")) return TravelAssistantFaqTopic.ComoReservar;
        if (ContainsAny(text, "pago", "tarjeta", "yape")) return TravelAssistantFaqTopic.MetodosPago;
        if (ContainsAny(text, "retenido", "retencion", "minutos", "tiempo")) return TravelAssistantFaqTopic.RetencionAsientos;
        if (ContainsAny(text, "descargar", "descarga", "pdf", "qr")) return TravelAssistantFaqTopic.DescargarPasaje;
        if (ContainsAny(text, "cuenta", "registrarme", "iniciar sesion")) return TravelAssistantFaqTopic.CuentaRequerida;
        if (ContainsAny(text, "dni", "documento", "abordar")) return TravelAssistantFaqTopic.DocumentosAbordar;
        return null;
    }

    private static bool ContainsAny(string text, params string[] keywords) => keywords.Any(text.Contains);

    private static DateOnly? ParseDate(string text, DateOnly today)
    {
        if (text.Contains("pasado manana", StringComparison.Ordinal)) return today.AddDays(2);
        if (text.Contains("manana", StringComparison.Ordinal)) return today.AddDays(1);
        if (text.Contains("hoy", StringComparison.Ordinal)) return today;
        for (var offset = 0; offset < Weekdays.Length; offset++)
        {
            if (!text.Contains(Weekdays[offset], StringComparison.Ordinal)) continue;
            var delta = ((offset - (int)today.DayOfWeek) + 7) % 7;
            return today.AddDays(delta);
        }
        return null;
    }

    private static (TimeOnly? From, TimeOnly? To) ParseTimeRange(string text)
    {
        if (text.Contains("por la manana", StringComparison.Ordinal) || text.Contains("temprano", StringComparison.Ordinal)) return (new TimeOnly(5, 0), new TimeOnly(11, 59));
        if (text.Contains("tarde", StringComparison.Ordinal)) return (new TimeOnly(12, 0), new TimeOnly(17, 59));
        if (text.Contains("noche", StringComparison.Ordinal)) return (new TimeOnly(18, 0), new TimeOnly(23, 59));
        var match = Regex.Match(text, @"(?:a las|desde las)\s*(\d{1,2})(?::(\d{2}))?");
        return match.Success && int.TryParse(match.Groups[1].Value, out var hour) && int.TryParse(match.Groups[2].Success ? match.Groups[2].Value : "0", out var minute) && hour < 24 && minute < 60
            ? (new TimeOnly(hour, minute), null)
            : (null, null);
    }

    private static decimal? ParseMaximumPrice(string text)
    {
        var priceMatch = Regex.Match(text, @"(?:maximo|hasta|tope)(?: de)?\s*s?/?\s*(\d{1,4})(?:[.,](\d{1,2}))?\s*(?:sol(?:es)?|s/)?");
        return priceMatch.Success && decimal.TryParse(priceMatch.Groups[1].Value + (priceMatch.Groups[2].Success ? "." + priceMatch.Groups[2].Value : string.Empty), CultureInfo.InvariantCulture, out var parsedPrice)
            ? parsedPrice
            : null;
    }

    private static bool ContainsCity(string text, string city) => Regex.IsMatch(text, $@"(?<![a-z0-9]){Regex.Escape(city)}(?![a-z0-9])", RegexOptions.CultureInvariant);

    private static string Normalize(string value)
    {
        var decomposed = value.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) builder.Append(char.IsLetterOrDigit(c) ? c : ' ');
        return Regex.Replace(builder.ToString(), @"\s+", " ").Trim();
    }
}
