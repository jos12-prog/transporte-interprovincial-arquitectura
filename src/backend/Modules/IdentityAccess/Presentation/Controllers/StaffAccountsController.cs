using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TransportPlatform.Modules.IdentityAccess.Application.Contracts;
using TransportPlatform.Modules.IdentityAccess.Application.Models;
using TransportPlatform.Modules.IdentityAccess.Application.UseCases;
using TransportPlatform.Modules.IdentityAccess.Domain.Roles;

namespace TransportPlatform.Modules.IdentityAccess.Presentation.Controllers;

[ApiController]
[Route("api/v1/admin")]
public sealed class StaffAccountsController(
    IUserRepository users,
    ListStaffAccountsUseCase listStaff,
    CreateStaffAccountUseCase createStaff,
    UpdateStaffAccountUseCase updateStaff,
    SetStaffAccountActiveUseCase setActive,
    ResetStaffPasswordUseCase resetPassword) : ControllerBase
{
    [HttpGet("staff-users")]
    [Authorize(Policy = "SuperAdmin")]
    [ProducesResponseType(typeof(IReadOnlyList<StaffUserDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListAdministrators([FromQuery] Guid? companyId, CancellationToken cancellationToken)
    {
        var result = await listStaff.ExecuteAsync(new StaffAccountQuery(IdentityRoles.AgencyAdmin, companyId), cancellationToken);
        return Ok(result);
    }

    [HttpPost("staff-users")]
    [Authorize(Policy = "SuperAdmin")]
    [ProducesResponseType(typeof(StaffAccountResult), StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateAdministrator([FromBody] StaffAccountRequest request, CancellationToken cancellationToken)
    {
        var result = await createStaff.ExecuteAsync(new CreateStaffAccountCommand(request.Details,
            IdentityRoles.AgencyAdmin, request.CompanyId, request.AgencyIds, request.AllowNoAgencies), cancellationToken);
        if (!result.Succeeded) return IdentityProblem(result.Failure!.Value, result.Detail);
        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    [HttpPut("staff-users/{userId:guid}")]
    [Authorize(Policy = "SuperAdmin")]
    public async Task<IActionResult> UpdateAdministrator(Guid userId, [FromBody] UpdateStaffRequest request, CancellationToken cancellationToken)
    {
        var existing = await users.FindByIdAsync(userId, cancellationToken);
        if (existing?.Role != IdentityRoles.AgencyAdmin) return NotFound(Problem(statusCode: 404, title: "Usuario no encontrado."));
        var result = await updateStaff.ExecuteAsync(new UpdateStaffAccountCommand(userId, request.Details,
            existing.CompanyId!.Value, request.AgencyIds), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : IdentityProblem(result.Failure!.Value, result.Detail);
    }

    [HttpPatch("staff-users/{userId:guid}/active")]
    [Authorize(Policy = "SuperAdmin")]
    public async Task<IActionResult> SetAdministratorActive(Guid userId, [FromBody] SetStaffActiveRequest request, CancellationToken cancellationToken)
    {
        var existing = await users.FindByIdAsync(userId, cancellationToken);
        if (existing?.Role != IdentityRoles.AgencyAdmin) return NotFound(Problem(statusCode: 404, title: "Usuario no encontrado."));
        var result = await setActive.ExecuteAsync(userId, request.IsActive, cancellationToken);
        return result.Succeeded ? Ok(result.Value) : IdentityProblem(result.Failure!.Value, result.Detail);
    }

    [HttpPost("staff-users/{userId:guid}/reset-password")]
    [Authorize(Policy = "SuperAdmin")]
    public async Task<IActionResult> ResetAdministratorPassword(Guid userId, CancellationToken cancellationToken)
    {
        var existing = await users.FindByIdAsync(userId, cancellationToken);
        if (existing?.Role != IdentityRoles.AgencyAdmin) return NotFound(Problem(statusCode: 404, title: "Usuario no encontrado."));
        var result = await resetPassword.ExecuteAsync(userId, cancellationToken);
        return result.Succeeded ? Ok(result.Value) : IdentityProblem(result.Failure!.Value, result.Detail);
    }

    [HttpGet("agencies/{agencyId:guid}/agents")]
    [Authorize(Policy = "AgencyCatalogAdminScope")]
    public async Task<IActionResult> ListAgents(Guid agencyId, CancellationToken cancellationToken)
    {
        if (!TryCompanyId(out var companyId)) return Forbid();
        var result = await listStaff.ExecuteAsync(new StaffAccountQuery(IdentityRoles.Agent, companyId, agencyId), cancellationToken);
        return Ok(result);
    }

    [HttpPost("agencies/{agencyId:guid}/agents")]
    [Authorize(Policy = "AgencyCatalogAdminScope")]
    public async Task<IActionResult> CreateAgent(Guid agencyId, [FromBody] StaffAccountDetails details, CancellationToken cancellationToken)
    {
        if (!TryCompanyId(out var companyId)) return Forbid();
        var result = await createStaff.ExecuteAsync(new CreateStaffAccountCommand(details, IdentityRoles.Agent,
            companyId, [agencyId]), cancellationToken);
        if (!result.Succeeded) return IdentityProblem(result.Failure!.Value, result.Detail);
        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    [HttpPut("agencies/{agencyId:guid}/agents/{userId:guid}")]
    [Authorize(Policy = "AgencyCatalogAdminScope")]
    public async Task<IActionResult> UpdateAgent(Guid agencyId, Guid userId, [FromBody] StaffAccountDetails details,
        CancellationToken cancellationToken)
    {
        if (!TryCompanyId(out var companyId)) return Forbid();
        var existing = await users.FindByIdAsync(userId, cancellationToken);
        if (existing?.Role != IdentityRoles.Agent || existing.CompanyId != companyId ||
            !existing.AgencyAssignments.Any(assignment => assignment.AgencyId == agencyId))
            return NotFound(Problem(statusCode: 404, title: "Usuario no encontrado."));
        var result = await updateStaff.ExecuteAsync(new UpdateStaffAccountCommand(userId, details, companyId, [agencyId]), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : IdentityProblem(result.Failure!.Value, result.Detail);
    }

    [HttpPatch("agencies/{agencyId:guid}/agents/{userId:guid}/active")]
    [Authorize(Policy = "AgencyCatalogAdminScope")]
    public async Task<IActionResult> SetAgentActive(Guid agencyId, Guid userId, [FromBody] SetStaffActiveRequest request,
        CancellationToken cancellationToken)
    {
        var existing = await users.FindByIdAsync(userId, cancellationToken);
        if (existing?.Role != IdentityRoles.Agent || !existing.AgencyAssignments.Any(assignment => assignment.AgencyId == agencyId))
            return NotFound(Problem(statusCode: 404, title: "Usuario no encontrado."));
        var result = await setActive.ExecuteAsync(userId, request.IsActive, cancellationToken);
        return result.Succeeded ? Ok(result.Value) : IdentityProblem(result.Failure!.Value, result.Detail);
    }

    [HttpPost("agencies/{agencyId:guid}/agents/{userId:guid}/reset-password")]
    [Authorize(Policy = "AgencyCatalogAdminScope")]
    public async Task<IActionResult> ResetAgentPassword(Guid agencyId, Guid userId, CancellationToken cancellationToken)
    {
        var existing = await users.FindByIdAsync(userId, cancellationToken);
        if (existing?.Role != IdentityRoles.Agent || !existing.AgencyAssignments.Any(assignment => assignment.AgencyId == agencyId))
            return NotFound(Problem(statusCode: 404, title: "Usuario no encontrado."));
        var result = await resetPassword.ExecuteAsync(userId, cancellationToken);
        return result.Succeeded ? Ok(result.Value) : IdentityProblem(result.Failure!.Value, result.Detail);
    }

    private bool TryCompanyId(out Guid companyId) => Guid.TryParse(User.FindFirstValue("company_id"), out companyId);

    private IActionResult IdentityProblem(IdentityFailure failure, string? detail) => Problem(
        statusCode: failure switch
        {
            IdentityFailure.Conflict => 409,
            IdentityFailure.NotFound => 404,
            IdentityFailure.Forbidden => 403,
            _ => 400
        },
        title: failure == IdentityFailure.Conflict ? "El usuario ya existe." : "Los datos enviados no son válidos.",
        detail: detail);

    public sealed record StaffAccountRequest(StaffAccountDetails Details, Guid CompanyId,
        IReadOnlyCollection<Guid> AgencyIds, bool AllowNoAgencies = false);
    public sealed record UpdateStaffRequest(StaffAccountDetails Details, IReadOnlyCollection<Guid> AgencyIds);
    public sealed record SetStaffActiveRequest(bool IsActive);
}
