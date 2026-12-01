using TransportPlatform.Modules.IdentityAccess.Domain.Entities;
using TransportPlatform.Modules.IdentityAccess.Domain.Roles;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class IdentityAccessDomainTests
{
    [Fact]
    public void NewUserDefaultsToActiveWithoutMandatoryPasswordChange()
    {
        var user = CreateUser(IdentityRoles.Agent);

        Assert.True(user.IsActive);
        Assert.False(user.MustChangePassword);
    }

    [Fact]
    public void UserCanBeDeactivatedAndReactivated()
    {
        var user = CreateUser(IdentityRoles.Agent);

        user.SetActive(false);
        Assert.False(user.IsActive);

        user.SetActive(true);
        Assert.True(user.IsActive);
    }

    [Fact]
    public void TemporaryPasswordRequiresChangeUntilARegularPasswordIsSet()
    {
        var user = CreateUser(IdentityRoles.Agent);

        user.SetTemporaryPasswordHash("temporary-hash");
        Assert.Equal("temporary-hash", user.PasswordHash);
        Assert.True(user.MustChangePassword);

        user.ChangePasswordHash("new-password-hash");
        Assert.Equal("new-password-hash", user.PasswordHash);
        Assert.False(user.MustChangePassword);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void PasswordTransitionsRejectAnEmptyHash(string passwordHash)
    {
        var user = CreateUser(IdentityRoles.Agent);

        Assert.Throws<ArgumentException>(() => user.SetTemporaryPasswordHash(passwordHash));
        Assert.Throws<ArgumentException>(() => user.ChangePasswordHash(passwordHash));
    }

    [Theory]
    [InlineData(IdentityRoles.Passenger)]
    [InlineData(IdentityRoles.Agent)]
    [InlineData(IdentityRoles.AgencyAdmin)]
    [InlineData(IdentityRoles.SuperAdmin)]
    public void UserAcceptsOnlyStableTechnicalRoleCodes(string role)
    {
        var user = CreateUser(role);
        Assert.Equal(role, user.Role);
    }

    [Theory]
    [InlineData("Pasajero")]
    [InlineData("Agente/Vendedor")]
    [InlineData("Administrador de Agencia")]
    [InlineData("Superadministrador")]
    [InlineData("unknown")]
    public void UserRejectsDisplayLabelsAndUnknownRoleCodes(string role)
    {
        Assert.Throws<ArgumentException>(() => CreateUser(role));
    }

    [Fact]
    public void AgencyScopedRolesCanReceiveUniqueCompanyAgencyAssignments()
    {
        var user = CreateUser(IdentityRoles.Agent);
        var companyId = user.CompanyId!.Value;
        var agencyId = Guid.NewGuid();

        user.AssignAgency(companyId, agencyId);

        var assignment = Assert.Single(user.AgencyAssignments);
        Assert.Equal(user.Id, assignment.UserId);
        Assert.Equal(companyId, assignment.CompanyId);
        Assert.Equal(agencyId, assignment.AgencyId);
        Assert.Throws<InvalidOperationException>(() => user.AssignAgency(companyId, agencyId));
    }

    [Fact]
    public void AgencyAdminCanReceiveMultipleAssignmentsOnlyWithinOneCompany()
    {
        var user = CreateUser(IdentityRoles.AgencyAdmin);
        var companyId = user.CompanyId!.Value;

        user.AssignAgency(companyId, Guid.NewGuid());
        user.AssignAgency(companyId, Guid.NewGuid());

        Assert.Equal(2, user.AgencyAssignments.Count);
        Assert.Throws<InvalidOperationException>(() => user.AssignAgency(Guid.NewGuid(), Guid.NewGuid()));
    }

    [Fact]
    public void AgentCanOnlyBeAssignedToOneAgency()
    {
        var user = CreateUser(IdentityRoles.Agent);
        user.AssignAgency(user.CompanyId!.Value, Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => user.AssignAgency(user.CompanyId.Value, Guid.NewGuid()));
    }

    [Theory]
    [InlineData(IdentityRoles.Agent)]
    [InlineData(IdentityRoles.AgencyAdmin)]
    public void AgencyScopedStaffRequiresCompanyId(string role)
    {
        Assert.Throws<ArgumentException>(() => new User(Guid.NewGuid(), "User Example", null,
            "user@example.test", "900000000", "hashed-value", role));
    }

    [Theory]
    [InlineData(IdentityRoles.Passenger)]
    [InlineData(IdentityRoles.SuperAdmin)]
    public void GlobalRolesRejectCompanyId(string role)
    {
        Assert.Throws<ArgumentException>(() => new User(Guid.NewGuid(), "User Example", "12345678",
            "user@example.test", "900000000", "hashed-value", role, companyId: Guid.NewGuid()));
    }

    [Fact]
    public void AgencyAssignmentMustMatchTheUsersCompany()
    {
        var user = CreateUser(IdentityRoles.Agent);

        Assert.Throws<InvalidOperationException>(() => user.AssignAgency(Guid.NewGuid(), Guid.NewGuid()));
        user.AssignAgency(user.CompanyId!.Value, Guid.NewGuid());
        Assert.Single(user.AgencyAssignments);
    }

    [Theory]
    [InlineData(IdentityRoles.Passenger)]
    [InlineData(IdentityRoles.SuperAdmin)]
    public void GlobalRolesCannotReceiveAgencyAssignments(string role)
    {
        Assert.Throws<InvalidOperationException>(() => CreateUser(role).AssignAgency(Guid.NewGuid(), Guid.NewGuid()));
    }

    private static User CreateUser(string role) => new(Guid.NewGuid(), "User Example", "12345678",
        "user@example.test", "900000000", "hashed-value", role,
        companyId: role is IdentityRoles.Agent or IdentityRoles.AgencyAdmin ? Guid.NewGuid() : null);
}
