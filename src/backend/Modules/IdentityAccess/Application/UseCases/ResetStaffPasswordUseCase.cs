using TransportPlatform.Modules.IdentityAccess.Application.Contracts;
using TransportPlatform.Modules.IdentityAccess.Application.Models;
using TransportPlatform.Modules.IdentityAccess.Application.Validation;

namespace TransportPlatform.Modules.IdentityAccess.Application.UseCases;

public sealed class ResetStaffPasswordUseCase(
    IUserRepository users,
    IPasswordHasher passwordHasher,
    ITemporaryPasswordGenerator temporaryPasswords)
{
    public async Task<IdentityResult<StaffAccountResult>> ExecuteAsync(
        Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByIdAsync(userId, cancellationToken);
        if (user is null || !StaffAccountValidator.IsManageableStaffRole(user.Role))
            return IdentityResult<StaffAccountResult>.Failed(IdentityFailure.NotFound);

        var temporaryPassword = temporaryPasswords.Generate();
        user.SetTemporaryPasswordHash(passwordHasher.Hash(user, temporaryPassword));
        await users.SaveAsync(user, cancellationToken);
        return IdentityResult<StaffAccountResult>.Success(new(StaffUserDto.From(user), temporaryPassword));
    }
}
