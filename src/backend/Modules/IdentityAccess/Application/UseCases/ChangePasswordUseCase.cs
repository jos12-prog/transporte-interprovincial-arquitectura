using TransportPlatform.Modules.IdentityAccess.Application.Contracts;
using TransportPlatform.Modules.IdentityAccess.Application.Models;

namespace TransportPlatform.Modules.IdentityAccess.Application.UseCases;

public sealed class ChangePasswordUseCase(IUserRepository users, IPasswordHasher hasher)
{
    public async Task<IdentityResult<bool>> ExecuteAsync(Guid userId, ChangePasswordCommand command,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || string.IsNullOrEmpty(command.CurrentPassword) ||
            string.IsNullOrEmpty(command.NewPassword) || command.NewPassword.Length < 8)
            return IdentityResult<bool>.Failed(IdentityFailure.InvalidInput,
                "La nueva contraseña debe tener al menos ocho caracteres.");

        var user = await users.FindByIdAsync(userId, cancellationToken);
        if (user is null) return IdentityResult<bool>.Failed(IdentityFailure.NotFound);
        if (!hasher.Verify(user, command.CurrentPassword))
            return IdentityResult<bool>.Failed(IdentityFailure.InvalidCredentials,
                "La contraseña actual es incorrecta.");

        user.ChangePasswordHash(hasher.Hash(user, command.NewPassword));
        await users.SaveAsync(user, cancellationToken);
        return IdentityResult<bool>.Success(true);
    }
}
