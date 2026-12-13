using System.Globalization;
using System.Text;

namespace TransportPlatform.Modules.QueriesReports.Application.UseCases;

public sealed record TravelAssistantCityResolution(string? City, bool IsAmbiguous, IReadOnlyList<string> Candidates);
public sealed record TravelAssistantCityMention(string City, int WordIndex, int Distance);
public sealed record TravelAssistantCityScan(IReadOnlyList<TravelAssistantCityMention> Mentions, IReadOnlyList<string> AmbiguousCities);

/// <summary>Matches city labels exactly first, then permits a unique typo correction of at most two edits.</summary>
public static class TravelAssistantCityMatcher
{
    public static TravelAssistantCityResolution Resolve(string? value, IReadOnlyCollection<string> allowedCities)
    {
        if (string.IsNullOrWhiteSpace(value)) return new(null, false, []);
        var normalized = Normalize(value);
        var exact = allowedCities.Where(city => Normalize(city) == normalized).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (exact.Length == 1) return new(exact[0], false, exact);
        if (exact.Length > 1) return new(null, true, exact);

        var distances = allowedCities.Select(city => (City: city, Distance: Levenshtein(normalized, Normalize(city))))
            .Where(candidate => candidate.Distance <= 2)
            .ToArray();
        if (distances.Length == 0) return new(null, false, []);
        var minimum = distances.Min(candidate => candidate.Distance);
        var closest = distances.Where(candidate => candidate.Distance == minimum)
            .Select(candidate => candidate.City).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return closest.Length == 1 ? new(closest[0], false, closest) : new(null, true, closest);
    }

    /// <summary>Scans words for one-word cities and bigrams for two-word cities.</summary>
    public static TravelAssistantCityScan FindMentions(string text, IReadOnlyList<string> allowedCities)
    {
        var words = NormalizeWords(text);
        var mentions = new List<TravelAssistantCityMention>();
        var ambiguous = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var index in Enumerable.Range(0, words.Length))
        {
            var candidatesAtPosition = new List<(string City, int Distance)>();
            foreach (var city in allowedCities)
            {
                var cityWordCount = NormalizeWords(city).Length;
                if (cityWordCount == 0 || index + cityWordCount > words.Length) continue;
                var phrase = string.Concat(words.Skip(index).Take(cityWordCount));
                var cityName = Normalize(city);
                var distance = Levenshtein(phrase, cityName);
                var introducedCity = (index == 0 && words.Length == cityWordCount)
                    || (index > 0 && words[index - 1] is "a" or "para" or "hacia" or "desde" or "viajar" or "viaje" or "viajes");
                if (distance > 0 && !introducedCity) continue;
                if (distance <= 2) candidatesAtPosition.Add((city, distance));
            }

            if (candidatesAtPosition.Count == 0) continue;
            var minimum = candidatesAtPosition.Min(candidate => candidate.Distance);
            var closest = candidatesAtPosition.Where(candidate => candidate.Distance == minimum)
                .Select(candidate => candidate.City).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (closest.Length == 1)
                mentions.Add(new TravelAssistantCityMention(closest[0], index, minimum));
            else
                foreach (var city in closest) ambiguous.Add(city);
        }

        return new TravelAssistantCityScan(mentions, ambiguous.OrderBy(city => city, StringComparer.OrdinalIgnoreCase).ToArray());
    }

    public static string Normalize(string value)
    {
        var decomposed = value.Trim().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(character)) builder.Append(char.ToLowerInvariant(character));
        }
        return builder.ToString();
    }

    private static string[] NormalizeWords(string value)
    {
        var decomposed = value.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark) continue;
            builder.Append(char.IsLetterOrDigit(character) ? character : ' ');
        }
        return builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }

    private static int Levenshtein(string left, string right)
    {
        if (left.Length == 0) return right.Length;
        if (right.Length == 0) return left.Length;
        var previous = Enumerable.Range(0, right.Length + 1).ToArray();
        for (var leftIndex = 1; leftIndex <= left.Length; leftIndex++)
        {
            var current = new int[right.Length + 1];
            current[0] = leftIndex;
            for (var rightIndex = 1; rightIndex <= right.Length; rightIndex++)
            {
                var substitution = previous[rightIndex - 1] + (left[leftIndex - 1] == right[rightIndex - 1] ? 0 : 1);
                current[rightIndex] = Math.Min(Math.Min(current[rightIndex - 1] + 1, previous[rightIndex] + 1), substitution);
            }
            previous = current;
        }
        return previous[right.Length];
    }
}
