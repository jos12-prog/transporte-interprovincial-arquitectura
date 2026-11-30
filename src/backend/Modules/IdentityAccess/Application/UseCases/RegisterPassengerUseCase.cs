using System.Text.RegularExpressions;
using TransportPlatform.Modules.IdentityAccess.Application.Contracts;
using TransportPlatform.Modules.IdentityAccess.Application.Models;
using TransportPlatform.Modules.IdentityAccess.Domain.Entities;
using TransportPlatform.Modules.IdentityAccess.Domain.Roles;

namespace TransportPlatform.Modules.IdentityAccess.Application.UseCases;

public sealed class RegisterPassengerUseCase(IUserRepository users, IPasswordHasher hasher)
{
    public async Task<IdentityResult<Guid>> ExecuteAsync(RegisterPassengerCommand command, CancellationToken cancellationToken = default)
    {
        var legacyNameParts = string.IsNullOrWhiteSpace(command.FullName) ? [] : command.FullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var firstNames = string.IsNullOrWhiteSpace(command.FirstNames)
            ? legacyNameParts.Length > 1 ? string.Join(' ', legacyNameParts.Take(legacyNameParts.Length - 1)) : command.FullName.Trim()
            : command.FirstNames.Trim();
        var lastNames = string.IsNullOrWhiteSpace(command.LastNames)
            ? legacyNameParts.Length > 1 ? legacyNameParts[^1] : string.Empty
            : command.LastNames.Trim();
        var fullName = string.IsNullOrWhiteSpace(command.LastNames) ? firstNames : $"{firstNames} {lastNames}";
        var documentType = string.IsNullOrWhiteSpace(command.DocumentType) ? "Dni" : command.DocumentType.Trim();
        var documentNumber = command.Dni?.Trim() ?? string.Empty;
        var phoneNumber = command.PhoneNumber?.Trim() ?? string.Empty;
        var validDocumentType = documentType.Equals("Dni", StringComparison.OrdinalIgnoreCase)
            ? Regex.IsMatch(documentNumber, "^\\d{8}$")
            : (documentType.Equals("Ce", StringComparison.OrdinalIgnoreCase) || documentType.Equals("Passport", StringComparison.OrdinalIgnoreCase)) &&
              Regex.IsMatch(documentNumber, "^[^\\s]{1,32}$");
        if (!command.TermsAccepted || string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(firstNames) ||
            !Regex.IsMatch(lastNames, "^[\\p{L}\\p{M} .'-]{1,100}$") ||
            !Regex.IsMatch(phoneNumber, "^9\\d{8}$") || !validDocumentType || !IsEmail(command.Email) ||
            string.IsNullOrWhiteSpace(command.Password) || command.Password.Length < 8)
            return IdentityResult<Guid>.Failed(IdentityFailure.InvalidInput);

        var email = command.Email.Trim().ToUpperInvariant();
        var normalizedDocumentNumber = documentNumber.ToUpperInvariant();
        if (await users.ExistsByEmailOrDniAsync(email, normalizedDocumentNumber, cancellationToken))
            return IdentityResult<Guid>.Failed(IdentityFailure.Conflict);

        var draft = new User(Guid.NewGuid(), fullName, normalizedDocumentNumber, email, phoneNumber, "pending",
            IdentityRoles.Passenger, firstNames, lastNames, documentType);
        var user = new User(draft.Id, draft.FullName, normalizedDocumentNumber, email, draft.PhoneNumber,
            hasher.Hash(draft, command.Password), IdentityRoles.Passenger, firstNames, lastNames, documentType);
        await users.AddAsync(user, cancellationToken);
        return IdentityResult<Guid>.Success(user.Id);
    }

    private static bool IsEmail(string? email) => !string.IsNullOrWhiteSpace(email) &&
        Regex.IsMatch(email.Trim(), "^[^\\s@]+@[^\\s@]+\\.[^\\s@]+$");
}
