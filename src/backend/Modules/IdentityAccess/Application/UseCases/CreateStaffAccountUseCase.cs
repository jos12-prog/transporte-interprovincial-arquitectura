using TransportPlatform.Modules.IdentityAccess.Application.Contracts;
using TransportPlatform.Modules.IdentityAccess.Application.Models;
using TransportPlatform.Modules.IdentityAccess.Application.Validation;
using TransportPlatform.Modules.IdentityAccess.Domain.Entities;
using TransportPlatform.Modules.IdentityAccess.Domain.Roles;

namespace TransportPlatform.Modules.IdentityAccess.Application.UseCases;

public sealed class CreateStaffAccountUseCase(
    IUserRepository users,
    IPasswordHasher passwordHasher,
    ITemporaryPasswordGenerator temporaryPasswords,
    IStaffAccountAgencyDirectory agencies)
{
    public async Task<IdentityResult<StaffAccountResult>> ExecuteAsync(
        CreateStaffAccountCommand command, CancellationToken cancellationToken = default)
    {
        if (!StaffAccountValidator.IsManageableStaffRole(command.Role))
            return IdentityResult<StaffAccountResult>.Failed(IdentityFailure.InvalidInput, "El rol de la cuenta no es válido.");

        var validation = StaffAccountValidator.ValidateDetails(command.Details);
        if (!validation.IsValid)
            return IdentityResult<StaffAccountResult>.Failed(IdentityFailure.InvalidInput, string.Join(" ", validation.Errors));

        var agencyValidation = command.Role == IdentityRoles.AgencyAdmin
            ? StaffAccountValidator.ValidateAgencyAdminScope(command.CompanyId, command.AgencyIds, command.AllowNoAgencies)
            : ValidateAgentScope(command.CompanyId, command.AgencyIds);
        if (!agencyValidation.IsValid)
            return IdentityResult<StaffAccountResult>.Failed(IdentityFailure.InvalidInput, string.Join(" ", agencyValidation.Errors));

        var normalizedEmail = StaffAccountValidator.NormalizeEmail(command.Details.Email);
        var normalizedDni = StaffAccountValidator.NormalizeDni(command.Details.Dni);
        if (await users.ExistsByEmailOrDniAsync(normalizedEmail, normalizedDni, null, cancellationToken))
            return IdentityResult<StaffAccountResult>.Failed(IdentityFailure.Conflict, "Ya existe un usuario con ese correo.");

        if (!await AgenciesAreValidAsync(command.CompanyId, command.AgencyIds, cancellationToken))
            return IdentityResult<StaffAccountResult>.Failed(IdentityFailure.InvalidInput, "Las agencias deben estar activas y pertenecer a la empresa indicada.");

        var temporaryPassword = temporaryPasswords.Generate();
        var user = new User(Guid.NewGuid(), $"{command.Details.FirstNames.Trim()} {command.Details.LastNames.Trim()}",
            normalizedDni, normalizedEmail, command.Details.PhoneNumber.Trim(), "pending", command.Role,
            command.Details.FirstNames, command.Details.LastNames, companyId: command.CompanyId);
        foreach (var agencyId in command.AgencyIds) user.AssignAgency(command.CompanyId, agencyId);
        user.SetTemporaryPasswordHash(passwordHasher.Hash(user, temporaryPassword));
        await users.AddAsync(user, cancellationToken);
        return IdentityResult<StaffAccountResult>.Success(new(StaffUserDto.From(user), temporaryPassword));
    }

    internal static StaffAccountValidationResult ValidateAgentScope(Guid companyId, IReadOnlyCollection<Guid> agencyIds)
    {
        if (agencyIds.Count != 1) return new(["Un agente debe tener una sola agencia asignada."]);
        return StaffAccountValidator.ValidateAgentScope(companyId, agencyIds.Single());
    }

    internal async Task<bool> AgenciesAreValidAsync(Guid companyId, IReadOnlyCollection<Guid> agencyIds,
        CancellationToken cancellationToken)
    {
        if (agencyIds.Count == 0) return true;
        var agencyScopes = await agencies.GetAgenciesAsync(agencyIds, cancellationToken);
        return agencyScopes.Count == agencyIds.Distinct().Count() && agencyScopes.All(agency =>
            agency.CompanyId == companyId && agency.CompanyIsActive && agency.AgencyIsActive);
    }
}
