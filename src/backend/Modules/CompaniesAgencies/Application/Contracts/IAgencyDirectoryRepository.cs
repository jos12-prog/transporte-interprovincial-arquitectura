using TransportPlatform.Shared.Contracts.Companies;

namespace TransportPlatform.Modules.CompaniesAgencies.Application.Contracts;

public interface IAgencyDirectoryRepository
{
    Task<IReadOnlyList<PublicCompanyStatus>> GetPublicCompanyStatusesAsync(
        IReadOnlyCollection<Guid> companyIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PublicAgencySummary>> GetPublicAgenciesAsync(
        IReadOnlyCollection<Guid> agencyIds,
        CancellationToken cancellationToken = default);
}
