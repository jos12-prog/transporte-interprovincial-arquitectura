namespace TransportPlatform.Modules.QueriesReports.Application.UseCases;

public sealed class AskTravelAssistantValidationException(IReadOnlyDictionary<string, string[]> errors)
    : Exception("The travel assistant request is invalid.")
{
    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;
}
