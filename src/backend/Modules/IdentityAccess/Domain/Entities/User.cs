using TransportPlatform.Modules.IdentityAccess.Domain.Roles;

namespace TransportPlatform.Modules.IdentityAccess.Domain.Entities;

public sealed class User
{
    private readonly List<UserAgencyAssignment> _agencyAssignments = [];

    private User() { }

    public User(Guid id, string fullName, string? normalizedDni, string normalizedEmail,
        string phoneNumber, string passwordHash, string role, string? firstNames = null,
        string? lastNames = null, string? documentType = null, Guid? companyId = null)
    {
        if (id == Guid.Empty) throw new ArgumentException("User id is required.", nameof(id));
        if (string.IsNullOrWhiteSpace(fullName)) throw new ArgumentException("Name is required.", nameof(fullName));
        if (string.IsNullOrWhiteSpace(normalizedEmail)) throw new ArgumentException("Email is required.", nameof(normalizedEmail));
        if (string.IsNullOrWhiteSpace(phoneNumber)) throw new ArgumentException("Phone number is required.", nameof(phoneNumber));
        if (string.IsNullOrWhiteSpace(passwordHash)) throw new ArgumentException("Password hash is required.", nameof(passwordHash));
        if (!IdentityRoles.IsKnown(role)) throw new ArgumentException("Unknown role code.", nameof(role));
        if (role == IdentityRoles.Passenger && string.IsNullOrWhiteSpace(normalizedDni))
            throw new ArgumentException("Passenger DNI is required.", nameof(normalizedDni));
        if (IdentityRoles.HasAgencyScope(role) && (companyId is null || companyId == Guid.Empty))
            throw new ArgumentException("Company id is required for agency-scoped staff.", nameof(companyId));
        if (!IdentityRoles.HasAgencyScope(role) && companyId is not null)
            throw new ArgumentException("Only agency-scoped staff can belong to a company.", nameof(companyId));

        Id = id;
        FullName = fullName.Trim();
        var nameParts = FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        FirstNames = string.IsNullOrWhiteSpace(firstNames) ? nameParts.FirstOrDefault() ?? FullName : firstNames.Trim();
        LastNames = string.IsNullOrWhiteSpace(lastNames) ? string.Join(' ', nameParts.Skip(1)) : lastNames.Trim();
        DocumentType = string.IsNullOrWhiteSpace(documentType) ? null : documentType.Trim();
        NormalizedDni = string.IsNullOrWhiteSpace(normalizedDni) ? null : normalizedDni.Trim();
        NormalizedEmail = normalizedEmail.Trim();
        PhoneNumber = phoneNumber.Trim();
        PasswordHash = passwordHash;
        Role = role;
        CompanyId = companyId;
    }

    public Guid Id { get; private set; }
    public string FullName { get; private set; } = string.Empty;
    public string FirstNames { get; private set; } = string.Empty;
    public string LastNames { get; private set; } = string.Empty;
    public string? DocumentType { get; private set; }
    public string? NormalizedDni { get; private set; }
    public string NormalizedEmail { get; private set; } = string.Empty;
    public string PhoneNumber { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public string Role { get; private set; } = string.Empty;
    public Guid? CompanyId { get; private set; }
    public bool IsActive { get; private set; } = true;
    public bool MustChangePassword { get; private set; }
    public IReadOnlyCollection<UserAgencyAssignment> AgencyAssignments => _agencyAssignments.AsReadOnly();

    public void SetActive(bool isActive) => IsActive = isActive;

    public void SetTemporaryPasswordHash(string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new ArgumentException("Password hash is required.", nameof(passwordHash));

        PasswordHash = passwordHash;
        MustChangePassword = true;
    }

    public void ChangePasswordHash(string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new ArgumentException("Password hash is required.", nameof(passwordHash));

        PasswordHash = passwordHash;
        MustChangePassword = false;
    }

    public void UpdateProfile(string firstNames, string lastNames, string? normalizedDni,
        string normalizedEmail, string phoneNumber)
    {
        if (string.IsNullOrWhiteSpace(firstNames)) throw new ArgumentException("First names are required.", nameof(firstNames));
        if (string.IsNullOrWhiteSpace(lastNames)) throw new ArgumentException("Last names are required.", nameof(lastNames));
        if (string.IsNullOrWhiteSpace(normalizedEmail)) throw new ArgumentException("Email is required.", nameof(normalizedEmail));
        if (string.IsNullOrWhiteSpace(phoneNumber)) throw new ArgumentException("Phone number is required.", nameof(phoneNumber));

        FirstNames = firstNames.Trim();
        LastNames = lastNames.Trim();
        FullName = $"{FirstNames} {LastNames}";
        NormalizedDni = string.IsNullOrWhiteSpace(normalizedDni) ? null : normalizedDni.Trim();
        NormalizedEmail = normalizedEmail.Trim();
        PhoneNumber = phoneNumber.Trim();
    }

    public void ReplaceAgencyAssignments(IReadOnlyCollection<Guid> agencyIds)
    {
        ArgumentNullException.ThrowIfNull(agencyIds);
        if (!IdentityRoles.HasAgencyScope(Role))
            throw new InvalidOperationException("Only agency-scoped staff can receive agency assignments.");
        if (CompanyId is null || CompanyId == Guid.Empty)
            throw new InvalidOperationException("Company id is required for agency assignments.");
        if (agencyIds.Count == 0 || agencyIds.Any(id => id == Guid.Empty) || agencyIds.Distinct().Count() != agencyIds.Count)
            throw new ArgumentException("Agency assignments must contain unique, non-empty ids.", nameof(agencyIds));
        if (Role == IdentityRoles.Agent && agencyIds.Count != 1)
            throw new InvalidOperationException("An agent can be assigned to only one agency.");

        _agencyAssignments.Clear();
        foreach (var agencyId in agencyIds)
            _agencyAssignments.Add(new UserAgencyAssignment(Id, CompanyId.Value, agencyId));
    }

    public void AssignAgency(Guid companyId, Guid agencyId)
    {
        if (!IdentityRoles.HasAgencyScope(Role))
            throw new InvalidOperationException("Only agency-scoped staff roles can be assigned to an agency.");
        if (companyId == Guid.Empty) throw new ArgumentException("Company id is required.", nameof(companyId));
        if (CompanyId != companyId)
            throw new InvalidOperationException("Agency assignments must belong to the user's company.");
        if (agencyId == Guid.Empty) throw new ArgumentException("Agency id is required.", nameof(agencyId));
        if (_agencyAssignments.Any(a => a.AgencyId == agencyId))
            throw new InvalidOperationException("The agency is already assigned to this user.");
        if (Role == IdentityRoles.Agent && _agencyAssignments.Count > 0)
            throw new InvalidOperationException("An agent can be assigned to only one agency.");
        _agencyAssignments.Add(new UserAgencyAssignment(Id, companyId, agencyId));
    }
}
