namespace TransportPlatform.Modules.SalesPayments.Application.Formatting;

public static class VehicleDisplayNameFormatter
{
    public static string Format(string? visibleName, string? modelName)
    {
        var visible = visibleName?.Trim() ?? string.Empty;
        var model = modelName?.Trim() ?? string.Empty;
        static string Normalize(string value) => string.Concat(value.Where(character => !char.IsWhiteSpace(character))).ToUpperInvariant();
        return string.IsNullOrWhiteSpace(model) || Normalize(visible) == Normalize(model) ? visible : $"{visible} · {model}";
    }
}
