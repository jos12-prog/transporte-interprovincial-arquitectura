using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TransportPlatform.Modules.QueriesReports.Application.UseCases;

namespace TransportPlatform.Modules.QueriesReports.Presentation;

[ApiController]
[Route("api/v1/admin/agencies/{agencyId:guid}/dashboard")]
[Authorize(Policy = "AgencyScope")]
[Authorize(Policy = "AgencyCatalogAdmin")]
public sealed class AgencyDashboardController(GetAgencyDashboardUseCase dashboard) : ControllerBase
{
    /// <summary>Devuelve las ventas, salidas próximas, ocupación y alertas de la agencia activa.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Get(Guid agencyId, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue("company_id"), out var companyId))
            return Problem(statusCode: 403, title: "Acceso denegado.", detail: "El token no contiene empresa.");
        var result = await dashboard.ExecuteAsync(companyId, agencyId, cancellationToken);
        return Ok(result);
    }
}
