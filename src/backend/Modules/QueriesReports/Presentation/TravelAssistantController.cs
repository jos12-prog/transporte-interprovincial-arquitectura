using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Logging;
using TransportPlatform.Modules.QueriesReports.Application.Contracts;
using TransportPlatform.Modules.QueriesReports.Application.UseCases;
using TransportPlatform.Shared.Contracts.Trips;

namespace TransportPlatform.Modules.QueriesReports.Presentation;

[ApiController]
[Route("api/v1/assistant/trip-query")]
[AllowAnonymous]
[EnableRateLimiting("assistant-by-ip")]
public sealed class TravelAssistantController(AskTravelAssistantUseCase useCase, ILogger<TravelAssistantController> logger) : ControllerBase
{
    /// <summary>Interpreta en español una consulta de viajes y devuelve resultados de búsqueda reales.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(TravelAssistantHttpResponse), StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Query([FromBody] TravelAssistantHttpRequest? request, CancellationToken cancellationToken)
    {
        try
        {
            var context = request?.Context is { } suppliedContext
                ? new TripQueryIntent(suppliedContext.Origin, suppliedContext.Destination, suppliedContext.Date,
                    ParseTime(suppliedContext.DepartureFrom), ParseTime(suppliedContext.DepartureTo), suppliedContext.MaxPrice, null)
                : null;
            var result = await useCase.ExecuteAsync(request?.Message, context, cancellationToken);
            var intent = result.Interpretation;
            return Ok(new TravelAssistantHttpResponse(result.Reply, new TravelAssistantIntentResponse(
                intent.Origin, intent.Destination, intent.Date, FormatTime(intent.DepartureFrom), FormatTime(intent.DepartureTo), intent.MaxPrice),
                result.Trips, result.ClarificationQuestion, intent.FaqTopic is { } topic ? FormatFaqTopic(topic) : null, true));
        }
        catch (AskTravelAssistantValidationException exception)
        {
            return BadRequest(new ValidationProblemDetails(exception.Errors.ToDictionary(item => item.Key, item => item.Value))
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "La consulta no es válida."
            });
        }
        catch (TravelAssistantUnavailableException exception)
        {
            logger.LogWarning("Travel assistant provider unavailable ({ExceptionType}).", exception.InnerException?.GetType().Name ?? exception.GetType().Name);
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "El asistente no está disponible. Usa el buscador.");
        }
    }

    private static string? FormatTime(TimeOnly? value) => value?.ToString("HH:mm", CultureInfo.InvariantCulture);
    private static string FormatFaqTopic(TravelAssistantFaqTopic topic) => topic switch
    {
        TravelAssistantFaqTopic.ComoReservar => "como_reservar",
        TravelAssistantFaqTopic.MetodosPago => "metodos_pago",
        TravelAssistantFaqTopic.RetencionAsientos => "retencion_asientos",
        TravelAssistantFaqTopic.DescargarPasaje => "descargar_pasaje",
        TravelAssistantFaqTopic.CuentaRequerida => "cuenta_requerida",
        TravelAssistantFaqTopic.DocumentosAbordar => "documentos_abordar",
        _ => throw new ArgumentOutOfRangeException(nameof(topic), topic, null)
    };
    private static TimeOnly? ParseTime(string? value) => TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? time : null;
}

public sealed record TravelAssistantHttpRequest(string? Message, TravelAssistantContextRequest? Context = null);
public sealed record TravelAssistantContextRequest(string? Origin, string? Destination, DateOnly? Date,
    string? DepartureFrom, string? DepartureTo, decimal? MaxPrice);
public sealed record TravelAssistantIntentResponse(string? Origin, string? Destination, DateOnly? Date,
    string? DepartureFrom, string? DepartureTo, decimal? MaxPrice);
public sealed record TravelAssistantHttpResponse(string Reply, TravelAssistantIntentResponse Interpretation,
    IReadOnlyList<TripSearchResult> Trips,
    string? ClarificationQuestion, string? FaqTopic, bool AiGenerated);
