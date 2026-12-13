using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using System.Security.Claims;
using TransportPlatform.Modules.Reservations.Application.Contracts;
using TransportPlatform.Modules.Reservations.Application.UseCases;
using TransportPlatform.Modules.Reservations.Domain.Enums;

namespace TransportPlatform.Modules.Reservations.Presentation;

public static class ReservationsEndpoints
{
    public static IEndpointRouteBuilder MapReservationsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1").WithTags("Reservations");

        group.MapGet("/trips/{tripId:guid}/seats", async (
                Guid tripId,
                GetTripSeatMapUseCase useCase,
                CancellationToken cancellationToken) =>
            {
                try
                {
                    var map = await useCase.ExecuteAsync(tripId, cancellationToken);
                    var response = new SeatMapResponse(map.TripId, map.Seats.Select(seat => new SeatMapSeatResponse(
                        seat.TripSeatId,
                        seat.Number,
                        seat.Row,
                        seat.Column,
                        seat.Floor,
                        seat.Status switch
                        {
                            TripSeatStatus.Available => "Available",
                            TripSeatStatus.Held => "Held",
                            TripSeatStatus.Confirmed => "Occupied",
                            _ => "Occupied"
                        })).ToArray(), map.VehicleDisplayName);
                    return (IResult)Results.Ok(response);
                }
                catch (ReservationValidationException exception)
                {
                    return Problem(StatusCodes.Status400BadRequest, "Solicitud inválida", exception.Message);
                }
                catch (ReservationNotFoundException exception)
                {
                    return Problem(StatusCodes.Status404NotFound, "Viaje no encontrado", exception.Message);
                }
            })
            .WithName("GetTripSeatMap")
            .WithSummary("Obtiene el mapa público de asientos de un viaje.")
            .Produces<SeatMapResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(policy => policy.RequireRole("passenger", "agent", "agency_admin"));

        group.MapPost("/reservations/holds", async (
                CreateReservationHoldRequest request,
                CreateReservationHoldUseCase useCase,
                HttpContext httpContext,
                CancellationToken cancellationToken) =>
            {
                try
                {
                    var userId = GetUserId(httpContext.User);
                    return (IResult)Results.Ok(await useCase.ExecuteAsync(request, userId, cancellationToken));
                }
                catch (ReservationValidationException exception)
                {
                    return Problem(StatusCodes.Status400BadRequest, "Solicitud inválida", exception.Message);
                }
                catch (ReservationNotFoundException exception)
                {
                    return Problem(StatusCodes.Status404NotFound, "Asientos no encontrados", exception.Message);
                }
                catch (ReservationConflictException exception)
                {
                    return Problem(StatusCodes.Status409Conflict, "Asiento no disponible", exception.Message);
                }
            })
            .WithName("CreateReservationHold")
            .WithSummary("Retiene entre uno y diez asientos durante diez minutos.")
            .Produces<ReservationHoldResult>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(policy => policy.RequireRole("passenger"));

        group.MapDelete("/reservations/holds/{id:guid}", async (
                Guid id,
                [FromHeader(Name = "X-Hold-Token")] string? holdToken,
                ReleaseReservationHoldUseCase useCase,
                HttpContext httpContext,
                CancellationToken cancellationToken) =>
            {
                try
                {
                    await useCase.ExecuteAsync(id, GetUserId(httpContext.User), holdToken, cancellationToken);
                    return (IResult)Results.NoContent();
                }
                catch (ReservationNotFoundException exception)
                {
                    return Problem(StatusCodes.Status404NotFound, "Retención no encontrada", exception.Message);
                }
                catch (ReservationConflictException exception)
                {
                    return Problem(StatusCodes.Status409Conflict, "La retención ya no está activa", exception.Message);
                }
            })
            .WithName("ReleaseReservationHold")
            .WithSummary("Libera los asientos de un hold usando el token del titular.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(policy => policy.RequireRole("passenger"));

        group.MapPut("/reservations/{id:guid}/passengers", async (
                Guid id,
                UpdateReservationCheckoutRequest request,
                UpdateReservationCheckoutUseCase useCase,
                HttpContext httpContext,
                CancellationToken cancellationToken) =>
            {
                try
                {
                    await useCase.ExecuteAsync(id, GetUserId(httpContext.User), request, cancellationToken);
                    return (IResult)Results.NoContent();
                }
                catch (ReservationValidationException exception)
                {
                    return Problem(StatusCodes.Status400BadRequest, "Datos de pasajeros inválidos", exception.Message);
                }
                catch (ReservationNotFoundException exception)
                {
                    return Problem(StatusCodes.Status404NotFound, "Reserva no encontrada", exception.Message);
                }
                catch (ReservationConflictException exception)
                {
                    return Problem(StatusCodes.Status409Conflict, "La retención ya no está activa", exception.Message);
                }
            })
            .WithName("UpdateReservationPassengers")
            .WithSummary("Guarda los datos privados de pasajeros en un hold propio.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(policy => policy.RequireRole("passenger"));

        return endpoints;
    }

    private static IResult Problem(int statusCode, string title, string detail) =>
        new TracedProblemResult(statusCode, title, detail);

    private sealed class TracedProblemResult(int statusCode, string title, string detail) : IResult
    {
        public Task ExecuteAsync(HttpContext httpContext) =>
            Results.Problem(
                    statusCode: statusCode,
                    title: title,
                    detail: detail,
                    extensions: new Dictionary<string, object?> { ["traceId"] = httpContext.TraceIdentifier })
                .ExecuteAsync(httpContext);
    }

    private static Guid GetUserId(ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub"), out var userId)
            ? userId
            : Guid.Empty;
}

public sealed record SeatMapResponse(Guid TripId, IReadOnlyList<SeatMapSeatResponse> Seats, string VehicleDisplayName = "");

public sealed record SeatMapSeatResponse(Guid TripSeatId, int Number, int? Row, int? Column, int Floor, string Status);
