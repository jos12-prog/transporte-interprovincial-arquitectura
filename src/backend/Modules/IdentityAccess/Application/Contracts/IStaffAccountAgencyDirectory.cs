using TransportPlatform.Modules.IdentityAccess.Application.Models;

namespace TransportPlatform.Modules.IdentityAccess.Application.Contracts;

public interface IStaffAccountAgencyDirectory
{
    Task<IReadOnlyList<StaffAgencyScope>> GetAgenciesAsync(
        IReadOnlyCollection<Guid> agencyIds, CancellationToken cancellationToken);
}

public interface ITemporaryPasswordGenerator
{
    string Generate();
}
