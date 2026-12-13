namespace TransportPlatform.Modules.QueriesReports.Application.Contracts;

public sealed class TravelAssistantUnavailableException : Exception
{
    public TravelAssistantUnavailableException() : base("Travel assistant provider is unavailable.")
    {
    }

    public TravelAssistantUnavailableException(Exception innerException)
        : base("Travel assistant provider is unavailable.", innerException)
    {
    }
}
