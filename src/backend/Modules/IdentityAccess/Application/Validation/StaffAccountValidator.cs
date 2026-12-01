using System.Text.RegularExpressions;
using TransportPlatform.Modules.IdentityAccess.Application.Models;
using TransportPlatform.Modules.IdentityAccess.Domain.Roles;

namespace TransportPlatform.Modules.IdentityAccess.Application.Validation;

public static partial class StaffAccountValidator
{
    public static StaffAccountValidationResult ValidateDetails(StaffAccountDetails? details)
    {
        if (details is null) return new(["Los datos del usuario son obligatorios."]);

        var errors = new List<string>();
        if (!NamePattern().IsMatch(details.FirstNames ?? string.Empty)) errors.Add("Los nombres no son válidos.");
        if (!NamePattern().IsMatch(details.LastNames ?? string.Empty)) errors.Add("Los apellidos no son válidos.");
        if (!string.IsNullOrWhiteSpace(details.Dni) && !DniPattern().IsMatch(details.Dni.Trim())) errors.Add("El DNI debe tener ocho dígitos.");
        if (!EmailPattern().IsMatch(details.Email?.Trim() ?? string.Empty)) errors.Add("El correo no es válido.");
        if (!PhonePattern().IsMatch(details.PhoneNumber?.Trim() ?? string.Empty)) errors.Add("El celular debe tener nueve dígitos e iniciar en 9.");
        return new(errors);
    }

    public static StaffAccountValidationResult ValidateAgencyAdminScope(
        Guid companyId, IReadOnlyCollection<Guid>? agencyIds, bool allowNoAgencies = false)
    {
        if (companyId == Guid.Empty) return new(["La empresa es obligatoria."]);
        if (agencyIds is null) return new(["Las agencias autorizadas son obligatorias."]);
        if (!allowNoAgencies && agencyIds.Count == 0) return new(["Se debe asignar al menos una agencia."]);
        if (agencyIds.Any(id => id == Guid.Empty) || agencyIds.Distinct().Count() != agencyIds.Count)
            return new(["Las agencias autorizadas deben ser identificadores válidos y únicos."]);
        return StaffAccountValidationResult.Valid;
    }

    public static StaffAccountValidationResult ValidateAgentScope(Guid companyId, Guid agencyId)
    {
        if (companyId == Guid.Empty || agencyId == Guid.Empty)
            return new(["La empresa y la agencia son obligatorias."]);
        return StaffAccountValidationResult.Valid;
    }

    public static bool IsManageableStaffRole(string? role) =>
        role is IdentityRoles.AgencyAdmin or IdentityRoles.Agent;

    public static string NormalizeEmail(string email) => email.Trim().ToUpperInvariant();
    public static string? NormalizeDni(string? dni) => string.IsNullOrWhiteSpace(dni) ? null : dni.Trim();

    [GeneratedRegex("^[\\p{L}\\p{M} .'-]{1,100}$")]
    private static partial Regex NamePattern();

    [GeneratedRegex("^\\d{8}$")]
    private static partial Regex DniPattern();

    [GeneratedRegex("^[^\\s@]+@[^\\s@]+\\.[^\\s@]+$")]
    private static partial Regex EmailPattern();

    [GeneratedRegex("^9\\d{8}$")]
    private static partial Regex PhonePattern();
}
