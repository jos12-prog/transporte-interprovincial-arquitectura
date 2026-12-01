using TransportPlatform.Shared.Contracts.Companies;

namespace TransportPlatform.Shared.Contracts.Administration;

public sealed record InitialAgencyAdministratorRequest(
    string? FirstNames,
    string? LastNames,
    string? Dni,
    string? Email,
    string? PhoneNumber);

public sealed record CompanyWithInitialAdministratorResult(
    CompanyAdminDto Company,
    Guid? AdministratorId,
    string? TemporaryPassword);

public sealed class StaffProvisioningException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

public interface IStaffAccountsCoordinator
{
    Task<CompanyWithInitialAdministratorResult> CreateCompanyAsync(
        SaveCompanyRequest company,
        InitialAgencyAdministratorRequest? initialAdministrator,
        CancellationToken cancellationToken = default);

    Task<AgencyAdminDto?> CreateAgencyAsync(Guid companyId, SaveAgencyRequest agency,
        CancellationToken cancellationToken = default);
}
