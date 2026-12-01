using TransportPlatform.Modules.IdentityAccess.Domain.Entities;

namespace TransportPlatform.Modules.IdentityAccess.Application.Models;

public sealed record StaffAccountDetails(
    string FirstNames,
    string LastNames,
    string? Dni,
    string Email,
    string PhoneNumber);

public sealed record CreateStaffAccountCommand(
    StaffAccountDetails Details,
    string Role,
    Guid CompanyId,
    IReadOnlyCollection<Guid> AgencyIds,
    bool AllowNoAgencies = false);

public sealed record UpdateStaffAccountCommand(
    Guid UserId,
    StaffAccountDetails Details,
    Guid CompanyId,
    IReadOnlyCollection<Guid> AgencyIds);

public sealed record StaffAccountQuery(string? Role = null, Guid? CompanyId = null, Guid? AgencyId = null);
public sealed record StaffAgencyScope(Guid AgencyId, Guid CompanyId, bool CompanyIsActive, bool AgencyIsActive);

public sealed record StaffUserDto(
    Guid Id,
    string FirstNames,
    string LastNames,
    string? Dni,
    string Email,
    string PhoneNumber,
    string Role,
    bool IsActive,
    bool MustChangePassword,
    Guid? CompanyId,
    IReadOnlyList<Guid> AgencyIds)
{
    public static StaffUserDto From(User user) => new(
        user.Id,
        user.FirstNames,
        user.LastNames,
        user.NormalizedDni,
        user.NormalizedEmail.ToLowerInvariant(),
        user.PhoneNumber,
        user.Role,
        user.IsActive,
        user.MustChangePassword,
        user.CompanyId,
        user.AgencyAssignments.Select(assignment => assignment.AgencyId).ToArray());
}

public sealed record StaffAccountResult(StaffUserDto User, string? TemporaryPassword = null);

public sealed record StaffAccountValidationResult(IReadOnlyList<string> Errors)
{
    public bool IsValid => Errors.Count == 0;
    public static StaffAccountValidationResult Valid { get; } = new([]);
}
