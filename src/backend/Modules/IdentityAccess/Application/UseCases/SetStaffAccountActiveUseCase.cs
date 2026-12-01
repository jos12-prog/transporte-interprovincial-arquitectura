using TransportPlatform.Modules.IdentityAccess.Application.Contracts;
using TransportPlatform.Modules.IdentityAccess.Application.Models;
using TransportPlatform.Modules.IdentityAccess.Application.Validation;

namespace TransportPlatform.Modules.IdentityAccess.Application.UseCases;

public sealed class SetStaffAccountActiveUseCase(IUserRepository users)
{
    public async Task<IdentityResult<StaffUserDto>> ExecuteAsync(
        Guid userId, bool isActive, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByIdAsync(userId, cancellationToken);
        if (user is null || !StaffAccountValidator.IsManageableStaffRole(user.Role))
            return IdentityResult<StaffUserDto>.Failed(IdentityFailure.NotFound);

        user.SetActive(isActive);
        await users.SaveAsync(user, cancellationToken);
        return IdentityResult<StaffUserDto>.Success(StaffUserDto.From(user));
    }
}
