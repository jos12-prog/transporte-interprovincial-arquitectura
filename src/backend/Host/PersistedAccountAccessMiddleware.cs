using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using TransportPlatform.Modules.IdentityAccess.Application.UseCases;

namespace TransportPlatform.Host;

public sealed class PersistedAccountAccessMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, CheckAuthenticatedUserAccessUseCase checkAccess,
        IProblemDetailsService problemDetailsService)
    {
        if (context.User.Identity?.IsAuthenticated == true &&
            Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            var decision = await checkAccess.ExecuteAsync(userId, context.Request.Path, context.RequestAborted);
            if (!decision.Allowed)
            {
                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = decision.Code == "PASSWORD_CHANGE_REQUIRED"
                        ? "Debes cambiar tu contraseña para continuar."
                        : "La cuenta está desactivada."
                };
                problem.Extensions["code"] = decision.Code;
                problem.Extensions["traceId"] = context.TraceIdentifier;
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await problemDetailsService.WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context,
                    ProblemDetails = problem
                });
                return;
            }
        }

        await next(context);
    }
}
