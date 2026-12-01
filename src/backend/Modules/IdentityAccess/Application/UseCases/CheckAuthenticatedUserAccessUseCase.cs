using TransportPlatform.Modules.IdentityAccess.Application.Contracts;
using TransportPlatform.Modules.IdentityAccess.Application.Models;

namespace TransportPlatform.Modules.IdentityAccess.Application.UseCases;

public sealed class CheckAuthenticatedUserAccessUseCase(IUserRepository users)
{
    private static readonly HashSet<string> AllowedWhilePasswordChangeRequired =
    [
        "/api/v1/auth/me",
        "/api/v1/auth/change-password"
    ];

    public async Task<AuthenticatedAccessDecision> ExecuteAsync(Guid userId, string requestPath,
        CancellationToken cancellationToken = default)
    {
        var user = await users.FindByIdAsync(userId, cancellationToken);
        if (user is null || !user.IsActive)
            return new(false, "ACCOUNT_INACTIVE");

        if (user.MustChangePassword && !AllowedWhilePasswordChangeRequired.Contains(NormalizePath(requestPath)))
            return new(false, "PASSWORD_CHANGE_REQUIRED");

        return new(true);
    }

    private static string NormalizePath(string? path) =>
        (path ?? string.Empty).TrimEnd('/').ToLowerInvariant();
}
