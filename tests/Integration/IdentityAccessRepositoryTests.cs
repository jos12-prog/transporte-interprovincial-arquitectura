using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using TransportPlatform.Modules.IdentityAccess.Domain.Entities;
using TransportPlatform.Modules.IdentityAccess.Domain.Roles;
using TransportPlatform.Modules.IdentityAccess.Infrastructure.Persistence;
using Xunit;

namespace TransportPlatform.Integration.Tests;

public sealed class IdentityAccessRepositoryTests
{
    [Fact]
    public async Task StaffQueriesAreScopedByCompanyAndAgencyAndReturnPersistedState()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16")
            .WithDatabase("identity_access_repository").WithUsername("test").WithPassword("test-password").Build();
        await postgres.StartAsync();
        var options = new DbContextOptionsBuilder<IdentityAccessDbContext>()
            .UseNpgsql(postgres.GetConnectionString(), npgsql =>
                npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "identity_access"))
            .Options;
        await using var db = new IdentityAccessDbContext(options);
        await db.Database.MigrateAsync();
        var repository = new EfUserRepository(db);
        var companyA = Guid.NewGuid();
        var companyB = Guid.NewGuid();
        var agencyA = Guid.NewGuid();
        var agencyB = Guid.NewGuid();
        var staffA = CreateStaff(IdentityRoles.AgencyAdmin, companyA, agencyA, "a@example.test");
        var staffB = CreateStaff(IdentityRoles.Agent, companyB, agencyB, "b@example.test");
        await repository.AddAsync(staffA, CancellationToken.None);
        await repository.AddAsync(staffB, CancellationToken.None);

        var companyResults = await repository.ListStaffAsync(null, companyA, null, CancellationToken.None);
        Assert.Equal(staffA.Id, Assert.Single(companyResults).Id);
        var agencyResults = await repository.ListStaffAsync(null, null, agencyB, CancellationToken.None);
        Assert.Equal(staffB.Id, Assert.Single(agencyResults).Id);

        staffA.SetTemporaryPasswordHash("new-hash");
        staffA.SetActive(false);
        await repository.SaveAsync(staffA, CancellationToken.None);
        var persisted = await repository.FindByIdAsync(staffA.Id, CancellationToken.None);
        Assert.NotNull(persisted);
        Assert.False(persisted.IsActive);
        Assert.True(persisted.MustChangePassword);
        Assert.Equal(companyA, persisted.CompanyId);
    }

    private static User CreateStaff(string role, Guid companyId, Guid agencyId, string email)
    {
        var user = new User(Guid.NewGuid(), "Test Staff", null, email.ToUpperInvariant(), "987654321",
            "password-hash", role, "Test", "Staff", companyId: companyId);
        user.AssignAgency(companyId, agencyId);
        return user;
    }
}
