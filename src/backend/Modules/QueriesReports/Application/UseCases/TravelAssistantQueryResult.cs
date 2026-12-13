using TransportPlatform.Modules.QueriesReports.Application.Contracts;

namespace TransportPlatform.Modules.QueriesReports.Application.UseCases;

public sealed record TravelAssistantQueryResult(
    string Reply,
    TripQueryIntent Interpretation,
    IReadOnlyList<TripSearchResult> Trips,
    string? ClarificationQuestion);
