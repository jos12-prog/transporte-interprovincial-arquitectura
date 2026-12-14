namespace TransportPlatform.Host;

internal static class ForwardedHeadersConfiguration
{
    public static int ParseForwardLimit(string? configuredValue)
    {
        if (string.IsNullOrWhiteSpace(configuredValue)) return 1;
        if (int.TryParse(configuredValue, out var limit) && limit > 0) return limit;
        throw new InvalidOperationException("FORWARDED_LIMIT must be a positive integer.");
    }
}
