namespace TransportPlatform.Modules.QueriesReports.Application.Contracts;

public sealed record TripQueryIntent(
    string? Origin,
    string? Destination,
    DateOnly? Date,
    TimeOnly? DepartureFrom,
    TimeOnly? DepartureTo,
    decimal? MaxPrice,
    string? ClarificationQuestion,
    TravelAssistantFaqTopic? FaqTopic = null);

public enum TravelAssistantFaqTopic
{
    ComoReservar,
    MetodosPago,
    RetencionAsientos,
    DescargarPasaje,
    CuentaRequerida,
    DocumentosAbordar
}
