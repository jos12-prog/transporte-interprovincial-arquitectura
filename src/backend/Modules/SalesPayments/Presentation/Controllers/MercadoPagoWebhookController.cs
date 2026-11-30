using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Application.UseCases;
using TransportPlatform.Modules.SalesPayments.Presentation.Security;

namespace TransportPlatform.Modules.SalesPayments.Presentation.Controllers;

[ApiController]
[Route("api/v1/payments/mercadopago/webhook")]
[AllowAnonymous]
[EnableRateLimiting("mercadopago-webhook")]
public sealed class MercadoPagoWebhookController(
    ReconcileMercadoPagoWebhookUseCase reconcileWebhook,
    IConfiguration configuration) : ControllerBase
{
    private const int MaximumBodyBytes = 32 * 1024;
    private static readonly TimeSpan ProcessingTimeout = TimeSpan.FromSeconds(15);

    [HttpPost]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Post(CancellationToken cancellationToken)
    {
        if (Request.ContentLength > MaximumBodyBytes)
            return Problem(statusCode: StatusCodes.Status413PayloadTooLarge, title: "El evento excede el tamaño permitido.");
        using var body = new MemoryStream();
        var buffer = new byte[4096];
        while (true)
        {
            var read = await Request.Body.ReadAsync(buffer, cancellationToken);
            if (read == 0) break;
            if (body.Length + read > MaximumBodyBytes)
                return Problem(statusCode: StatusCodes.Status413PayloadTooLarge, title: "El evento excede el tamaño permitido.");
            await body.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }

        string? paymentId;
        try
        {
            using var document = JsonDocument.Parse(body.ToArray());
            paymentId = Request.Query["data.id"].FirstOrDefault() ?? ReadDataId(document.RootElement);
        }
        catch (JsonException)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "El evento webhook no contiene JSON válido.");
        }

        var requestId = Request.Headers["x-request-id"].FirstOrDefault();
        var signature = Request.Headers["x-signature"].FirstOrDefault();
        var webhookSecret = configuration["MERCADOPAGO_WEBHOOK_SECRET"] ?? configuration["Payments:MercadoPago:WebhookSecret"];
        if (string.IsNullOrWhiteSpace(paymentId) || !MercadoPagoWebhookSignatureValidator.IsValid(paymentId, requestId, signature, webhookSecret))
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Firma de webhook inválida.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(ProcessingTimeout);
        try
        {
            var result = await reconcileWebhook.ExecuteAsync(paymentId, timeout.Token);
            return Ok(new { status = result.Status });
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Ok(new { status = "Pending" });
        }
        catch (OnlinePaymentValidationException exception)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Evento webhook inválido.", detail: exception.Message);
        }
    }

    private static string? ReadDataId(JsonElement root) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object &&
        data.TryGetProperty("id", out var id) && (id.ValueKind == JsonValueKind.String || id.ValueKind == JsonValueKind.Number)
            ? id.ToString()
            : null;
}
