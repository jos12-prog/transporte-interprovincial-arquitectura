using TransportPlatform.Modules.IdentityAccess.Application.Contracts;
using TransportPlatform.Modules.IdentityAccess.Application.Models;
using TransportPlatform.Modules.IdentityAccess.Application.Validation;

namespace TransportPlatform.Modules.IdentityAccess.Application.UseCases;

public sealed class ListStaffAccountsUseCase(IUserRepository users)
{
    public async Task<IReadOnlyList<StaffUserDto>> ExecuteAsync(
        StaffAccountQuery query, CancellationToken cancellationToken = default)
    {
        if (query.Role is not null && !StaffAccountValidator.IsManageableStaffRole(query.Role))
            return Array.Empty<StaffUserDto>();
        var records = await users.ListStaffAsync(query.Role, query.CompanyId, query.AgencyId, cancellationToken);
        return records.Select(StaffUserDto.From).ToArray();
    }
}
