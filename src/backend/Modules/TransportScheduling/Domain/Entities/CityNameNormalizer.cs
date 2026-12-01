using System.Globalization;
using System.Text;

namespace TransportPlatform.Modules.TransportScheduling.Domain.Entities;

public static class CityNameNormalizer
{
    public static string NormalizeDisplay(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("A non-empty value is required.", nameof(value));

        var collapsed = string.Join(' ', value.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return CultureInfo.GetCultureInfo("es-PE").TextInfo.ToTitleCase(collapsed.ToLower(CultureInfo.GetCultureInfo("es-PE")));
    }

    public static string ComparisonKey(string value)
    {
        var normalized = NormalizeDisplay(value).Normalize(NormalizationForm.FormD);
        var withoutMarks = new string(normalized.Where(character => CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark).ToArray());
        return string.Concat(withoutMarks.Where(character => !char.IsWhiteSpace(character))).ToUpperInvariant();
    }
}
