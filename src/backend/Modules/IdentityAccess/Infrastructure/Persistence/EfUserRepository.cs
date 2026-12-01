using Microsoft.EntityFrameworkCore;
using TransportPlatform.Modules.IdentityAccess.Application.Contracts;
using TransportPlatform.Modules.IdentityAccess.Domain.Entities;
using TransportPlatform.Modules.IdentityAccess.Domain.Roles;

namespace TransportPlatform.Modules.IdentityAccess.Infrastructure.Persistence;

public sealed class EfUserRepository(IdentityAccessDbContext dbContext) : IUserRepository
{
    public Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Users.Include(user => user.AgencyAssignments).SingleOrDefaultAsync(user => user.Id == id, cancellationToken);

    public Task<User?> FindByIdentifierAsync(string normalizedIdentifier, CancellationToken cancellationToken) =>
        dbContext.Users.Include(user => user.AgencyAssignments)
            .SingleOrDefaultAsync(user => user.NormalizedEmail == normalizedIdentifier || user.NormalizedDni == normalizedIdentifier, cancellationToken);

    public Task<bool> ExistsByEmailOrDniAsync(string normalizedEmail, string normalizedDni, CancellationToken cancellationToken) =>
        ExistsByEmailOrDniAsync(normalizedEmail, normalizedDni, null, cancellationToken);

    public Task<bool> ExistsByEmailOrDniAsync(string normalizedEmail, string? normalizedDni, Guid? exceptUserId,
        CancellationToken cancellationToken)
    {
        var query = dbContext.Users.AsQueryable();
        if (exceptUserId is { } userId) query = query.Where(user => user.Id != userId);
        return query.AnyAsync(user => user.NormalizedEmail == normalizedEmail ||
            (normalizedDni != null && user.NormalizedDni == normalizedDni), cancellationToken);
    }

    public async Task<IReadOnlyList<User>> ListStaffAsync(string? role, Guid? companyId, Guid? agencyId,
        CancellationToken cancellationToken)
    {
        var query = dbContext.Users.Include(user => user.AgencyAssignments)
            .Where(user => user.Role == IdentityRoles.AgencyAdmin || user.Role == IdentityRoles.Agent);
        if (role is not null) query = query.Where(user => user.Role == role);
        if (companyId is { } requestedCompanyId) query = query.Where(user => user.CompanyId == requestedCompanyId);
        if (agencyId is { } requestedAgencyId)
            query = query.Where(user => user.AgencyAssignments.Any(assignment => assignment.AgencyId == requestedAgencyId));
        return await query.OrderBy(user => user.LastNames).ThenBy(user => user.FirstNames).ToListAsync(cancellationToken);
    }

    public async Task AddAsync(User user, CancellationToken cancellationToken)
    {
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task SaveAsync(User user, CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);
}
