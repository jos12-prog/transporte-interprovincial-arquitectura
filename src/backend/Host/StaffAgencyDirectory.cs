using TransportPlatform.Modules.IdentityAccess.Application.Contracts;
using TransportPlatform.Modules.IdentityAccess.Application.Models;
using TransportPlatform.Shared.Contracts.Modules;

namespace TransportPlatform.Host;

public sealed class StaffAgencyDirectory(ICompaniesAgenciesAdminApi companies) : IStaffAccountAgencyDirectory
{
    public async Task<IReadOnlyList<StaffAgencyScope>> GetAgenciesAsync(IReadOnlyCollection<Guid> agencyIds,
        CancellationToken cancellationToken)
    {
        var statuses = await companies.GetAgencyCompanyStatusesAsync(agencyIds, cancellationToken);
        return statuses.Select(item => new StaffAgencyScope(item.AgencyId, item.CompanyId,
            item.CompanyIsActive, item.AgencyIsActive)).ToArray();
    }
}
