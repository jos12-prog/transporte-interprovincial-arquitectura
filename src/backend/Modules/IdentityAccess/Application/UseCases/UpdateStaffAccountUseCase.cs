using TransportPlatform.Modules.IdentityAccess.Application.Contracts;
using TransportPlatform.Modules.IdentityAccess.Application.Models;
using TransportPlatform.Modules.IdentityAccess.Application.Validation;
using TransportPlatform.Modules.IdentityAccess.Domain.Roles;

namespace TransportPlatform.Modules.IdentityAccess.Application.UseCases;

public sealed class UpdateStaffAccountUseCase(IUserRepository users, IStaffAccountAgencyDirectory agencies)
{
    public async Task<IdentityResult<StaffUserDto>> ExecuteAsync(
        UpdateStaffAccountCommand command, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByIdAsync(command.UserId, cancellationToken);
        if (user is null || !StaffAccountValidator.IsManageableStaffRole(user.Role))
            return IdentityResult<StaffUserDto>.Failed(IdentityFailure.NotFound);

        var validation = StaffAccountValidator.ValidateDetails(command.Details);
        if (!validation.IsValid)
            return IdentityResult<StaffUserDto>.Failed(IdentityFailure.InvalidInput, string.Join(" ", validation.Errors));
        if (command.CompanyId != user.CompanyId)
            return IdentityResult<StaffUserDto>.Failed(IdentityFailure.InvalidInput, "No se puede cambiar la empresa de la cuenta.");

        var scopeValidation = user.Role == IdentityRoles.AgencyAdmin
            ? StaffAccountValidator.ValidateAgencyAdminScope(command.CompanyId, command.AgencyIds)
            : CreateStaffAccountUseCase.ValidateAgentScope(command.CompanyId, command.AgencyIds);
        if (!scopeValidation.IsValid)
            return IdentityResult<StaffUserDto>.Failed(IdentityFailure.InvalidInput, string.Join(" ", scopeValidation.Errors));
        if (!await ValidateAgenciesAsync(command.CompanyId, command.AgencyIds, cancellationToken))
            return IdentityResult<StaffUserDto>.Failed(IdentityFailure.InvalidInput, "Las agencias deben estar activas y pertenecer a la empresa indicada.");

        var email = StaffAccountValidator.NormalizeEmail(command.Details.Email);
        var dni = StaffAccountValidator.NormalizeDni(command.Details.Dni);
        if (await users.ExistsByEmailOrDniAsync(email, dni, user.Id, cancellationToken))
            return IdentityResult<StaffUserDto>.Failed(IdentityFailure.Conflict, "Ya existe un usuario con ese correo.");

        user.UpdateProfile(command.Details.FirstNames, command.Details.LastNames, dni, email, command.Details.PhoneNumber);
        user.ReplaceAgencyAssignments(command.AgencyIds.ToArray());
        await users.SaveAsync(user, cancellationToken);
        return IdentityResult<StaffUserDto>.Success(StaffUserDto.From(user));
    }

    private async Task<bool> ValidateAgenciesAsync(Guid companyId, IReadOnlyCollection<Guid> agencyIds,
        CancellationToken cancellationToken)
    {
        var results = await agencies.GetAgenciesAsync(agencyIds, cancellationToken);
        return results.Count == agencyIds.Distinct().Count() && results.All(agency =>
            agency.CompanyId == companyId && agency.CompanyIsActive && agency.AgencyIsActive);
    }
}
