using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Application.UseCases;

namespace TransportPlatform.Modules.SalesPayments.Presentation.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class OnlinePaymentsController(
    StartOnlinePaymentUseCase startPayment,
    GetPassengerReservationsUseCase passengerReservations,
    GetDigitalTicketPdfUseCase ticketPdf,
    ITicketPdfGenerator pdfGenerator,
    IConfiguration configuration) : ControllerBase
{
    /// <summary>Devuelve solo la clave pública y configuración no secreta de Mercado Pago Checkout Bricks.</summary>
    [HttpGet("payments/config")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PaymentCheckoutConfiguration), StatusCodes.Status200OK)]
    public IActionResult Configuration() => Ok(new PaymentCheckoutConfiguration(
        configuration["MERCADOPAGO_PUBLIC_KEY"] ?? configuration["Payments:MercadoPago:PublicKey"] ?? string.Empty,
        "PEN", "decimal", configuration["PAYMENTS_PROVIDER"] ?? configuration["Payments:Provider"] ?? "Fake"));

    /// <summary>Lista las reservas y pasajes de la sesión autenticada.</summary>
    [HttpGet("me/reservations")]
    [Authorize(Roles = "passenger")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> MyReservations(CancellationToken cancellationToken) =>
        Ok(await passengerReservations.ExecuteAsync(GetPassengerId(), cancellationToken));

    /// <summary>Descarga el PDF de un pasaje digital propio.</summary>
    [HttpGet("me/tickets/{code}/pdf")]
    [Authorize(Roles = "passenger")]
    [Produces("application/pdf")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> TicketPdf(string code, CancellationToken cancellationToken)
    {
        var data = await ticketPdf.ExecuteAsync(GetPassengerId(), code, cancellationToken);
        if (data is null) return Problem(statusCode: StatusCodes.Status404NotFound, title: "Pasaje no encontrado.");
        return File(pdfGenerator.Generate(data), "application/pdf", $"{code}.pdf");
    }

    /// <summary>Devuelve el QR de un pasaje digital propio; el contenido es únicamente su código.</summary>
    [HttpGet("me/tickets/{code}/qr")]
    [Authorize(Roles = "passenger")]
    [Produces("image/svg+xml")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> TicketQr(string code, CancellationToken cancellationToken)
    {
        var data = await ticketPdf.ExecuteAsync(GetPassengerId(), code, cancellationToken);
        if (data is null) return Problem(statusCode: StatusCodes.Status404NotFound, title: "Pasaje no encontrado.");
        return File(pdfGenerator.GenerateQrSvg(data.Tickets.Single().Code), "image/svg+xml");
    }

    /// <summary>Inicia o reconcilia idempotentemente el pago de una reserva digital propia.</summary>
    [HttpPost("reservations/{reservationId:guid}/payments")]
    [Authorize(Roles = "passenger")]
    [ProducesResponseType(typeof(OnlinePaymentResult), StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Start(Guid reservationId, [FromBody] StartOnlinePaymentHttpRequest request,
        CancellationToken cancellationToken)
    {
        var passengerId = GetPassengerId();
        try
        {
            var result = await startPayment.ExecuteAsync(reservationId, passengerId, request.ClientRequestId,
                request.Token ?? string.Empty, cancellationToken, request.PaymentMethodId ?? "visa", request.Installments,
                request.IdentificationType, request.IdentificationNumber);
            return Ok(result);
        }
        catch (OnlinePaymentValidationException exception)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Solicitud de pago inválida.", detail: exception.Message);
        }
        catch (OnlinePaymentNotFoundException exception)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Reserva no encontrada.", detail: exception.Message);
        }
        catch (OnlinePaymentConflictException exception)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "No se pudo iniciar el pago.", detail: exception.Message);
        }
    }

    private Guid GetPassengerId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(raw, out var passengerId) ? passengerId : Guid.Empty;
    }
}

public sealed record StartOnlinePaymentHttpRequest(Guid ClientRequestId, string? Token, string? PaymentMethodId = null,
    int Installments = 1, string? IdentificationType = null, string? IdentificationNumber = null);
public sealed record PaymentCheckoutConfiguration(string PublicKey, string Currency, string AmountUnit, string Provider);
