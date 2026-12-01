using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Application.UseCases;
using TransportPlatform.Modules.SalesPayments.Domain.Enums;
using TransportPlatform.Shared.Contracts.Modules;

namespace TransportPlatform.Modules.SalesPayments.Presentation.Controllers;

[ApiController]
[Route("api/v1/staff/agencies/{agencyId:guid}")]
[Authorize(Policy = "AgencyScope", Roles = "agent,agency_admin")]
public sealed class CounterSalesController(
    GetCounterDeparturesUseCase getDepartures,
    CreateCounterSaleUseCase createSale,
    GetCounterSalesUseCase getSales,
    ICounterSalesReadRepository salesRepository,
    ICounterSaleTripReader tripReader,
    ICompaniesAgenciesApi companiesAgencies,
    ITicketPdfGenerator pdfGenerator) : ControllerBase
{
    /// <summary>Lista las salidas y el resumen de ventas propios de la agencia para una fecha de Lima.</summary>
    [HttpGet("departures")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Departures(Guid agencyId, [FromQuery] DateOnly? date, CancellationToken cancellationToken)
    {
        try
        {
            var result = await getDepartures.ExecuteAsync(agencyId, GetActor(), date, cancellationToken);
            return Ok(new { departures = result.Departures, summary = result.Summary });
        }
        catch (CounterSaleConflictException exception) { return Problem(statusCode: 403, title: "Acceso denegado.", detail: exception.Message); }
    }

    /// <summary>Confirma una venta presencial con pasajeros y pago en una transacción.</summary>
    [HttpPost("counter-sales")]
    [ProducesResponseType(typeof(CounterSaleResult), StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(Guid agencyId, [FromBody] CreateCounterSaleHttpRequest request, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<PaymentMethod>(request.PaymentMethod, true, out var paymentMethod) ||
            !Enum.IsDefined(paymentMethod))
            return Problem(statusCode: 400, title: "Datos de pago inválidos.", detail: "paymentMethod debe ser Cash, YapePlin o Pos.");

        try
        {
            var result = await createSale.ExecuteAsync(agencyId, GetActor(), new CreateCounterSaleRequest(
                request.ClientRequestId, request.TripId, request.TripSeatIds, request.Passengers,
                paymentMethod, request.AmountReceived, request.OperationCode, request.WhatsappConsent), cancellationToken);
            return StatusCode(StatusCodes.Status201Created, result);
        }
        catch (CounterSaleValidationException exception) { return Problem(statusCode: 400, title: "Solicitud inválida.", detail: exception.Message); }
        catch (CounterSaleNotFoundException exception) { return Problem(statusCode: 404, title: "Recurso no encontrado.", detail: exception.Message); }
        catch (CounterSaleConflictException exception) { return Problem(statusCode: 409, title: "No se pudo completar la venta.", detail: exception.Message); }
    }

    /// <summary>Lista las ventas del agente autenticado en la agencia.</summary>
    [HttpGet("counter-sales")]
    [ProducesResponseType(typeof(CounterSalesDayResult), StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> List(Guid agencyId, [FromQuery] DateOnly? date, [FromQuery] string? status,
        [FromQuery] string? method, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(status) &&
            (!Enum.TryParse<SaleStatus>(status, true, out var parsedStatus) || !Enum.IsDefined(parsedStatus)))
            return Problem(statusCode: 400, title: "Filtro inválido.", detail: "status debe ser Issued.");

        PaymentMethod? paymentMethod = null;
        if (!string.IsNullOrWhiteSpace(method))
        {
            if (!Enum.TryParse<PaymentMethod>(method, true, out var parsed) || !Enum.IsDefined(parsed))
                return Problem(statusCode: 400, title: "Filtro inválido.", detail: "method debe ser Cash, YapePlin o Pos.");
            paymentMethod = parsed;
        }

        try { return Ok(await getSales.ExecuteAsync(agencyId, GetActor(), date, status, paymentMethod, cancellationToken)); }
        catch (CounterSaleConflictException exception) { return Problem(statusCode: 403, title: "Acceso denegado.", detail: exception.Message); }
    }

    /// <summary>Obtiene el detalle de una venta propia, incluidos sus pasajes emitidos.</summary>
    [HttpGet("counter-sales/{saleId:guid}")]
    [ProducesResponseType(typeof(CounterSaleDetail), StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Detail(Guid agencyId, Guid saleId, CancellationToken cancellationToken)
    {
        var actor = GetActor();
        if (!actor.AgencyIds.Contains(agencyId)) return Forbid();
        var result = await salesRepository.GetSaleAsync(saleId, agencyId, actor.UserId, cancellationToken);
        return result is null ? Problem(statusCode: 404, title: "Venta no encontrada.") : Ok(result);
    }

    /// <summary>Descarga el PDF de una venta propia, con un pasaje por página y QR sin datos personales.</summary>
    [HttpGet("counter-sales/{saleId:guid}/tickets.pdf")]
    [Produces("application/pdf")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> TicketsPdf(Guid agencyId, Guid saleId, CancellationToken cancellationToken)
    {
        var actor = GetActor();
        if (!actor.AgencyIds.Contains(agencyId)) return Forbid();
        var detail = await salesRepository.GetSaleAsync(saleId, agencyId, actor.UserId, cancellationToken);
        if (detail is null) return Problem(statusCode: 404, title: "Venta no encontrada.");
        var trip = await tripReader.GetTripAsync(detail.Sale.TripId, cancellationToken);
        var agency = (await companiesAgencies.GetPublicAgenciesAsync([agencyId], cancellationToken)).SingleOrDefault();
        if (trip is null || agency is null) return Problem(statusCode: 404, title: "Venta no encontrada.");
        var tickets = detail.Sale.Tickets.Select(ticket => new TicketPdfItem(ticket.Code,
            ticket.PassengerFirstNames, ticket.PassengerLastNames, ticket.PassengerDni,
            ticket.SeatNumber, ticket.Floor, detail.Sale.UnitPrice)).ToArray();
        var pdf = pdfGenerator.Generate(new CounterSalePdfData(detail.Sale.SaleCode, agency.CompanyName,
            trip.Origin, trip.Destination, trip.DepartureAtUtc, detail.Sale.PaymentMethod,
            User.FindFirstValue("name") ?? User.FindFirstValue(ClaimTypes.Name) ?? User.FindFirstValue(ClaimTypes.Email) ?? actor.UserId.ToString(),
            agency.AgencyName, tickets));
        return File(pdf, "application/pdf", $"{detail.Sale.SaleCode}.pdf");
    }

    private CounterSaleActor GetActor()
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        var companyIdValue = User.FindFirstValue("company_id");
        var agencyIds = User.FindAll("agency_ids").Select(claim => Guid.TryParse(claim.Value, out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty).ToHashSet();
        return new CounterSaleActor(
            Guid.TryParse(userIdValue, out var userId) ? userId : Guid.Empty,
            Guid.TryParse(companyIdValue, out var companyId) ? companyId : Guid.Empty,
            User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty,
            agencyIds);
    }
}

public sealed record CreateCounterSaleHttpRequest(
    Guid ClientRequestId,
    Guid TripId,
    IReadOnlyList<Guid> TripSeatIds,
    IReadOnlyList<CounterSalePassengerInput> Passengers,
    string PaymentMethod,
    decimal? AmountReceived,
    string? OperationCode,
    bool WhatsappConsent = false);
