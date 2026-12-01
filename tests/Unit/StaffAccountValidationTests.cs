using TransportPlatform.Modules.IdentityAccess.Application.Models;
using TransportPlatform.Modules.IdentityAccess.Application.Validation;
using TransportPlatform.Modules.IdentityAccess.Domain.Roles;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class StaffAccountValidationTests
{
    [Fact]
    public void ValidStaffDetailsAllowAnOptionalDni()
    {
        var withDni = StaffAccountValidator.ValidateDetails(ValidDetails(Dni: "12345678"));
        var withoutDni = StaffAccountValidator.ValidateDetails(ValidDetails(Dni: null));

        Assert.True(withDni.IsValid);
        Assert.True(withoutDni.IsValid);
        Assert.Equal("USER@EXAMPLE.TEST", StaffAccountValidator.NormalizeEmail(" user@example.test "));
        Assert.Null(StaffAccountValidator.NormalizeDni("  "));
    }

    [Theory]
    [InlineData("123", "user@example.test", "987654321")]
    [InlineData("12345678", "bad-email", "987654321")]
    [InlineData("12345678", "user@example.test", "887654321")]
    [InlineData("12345678", "user@example.test", "98765432")]
    public void InvalidDniEmailOrPhoneIsReported(string? dni, string email, string phone)
    {
        var result = StaffAccountValidator.ValidateDetails(ValidDetails(dni, email, phone));
        Assert.False(result.IsValid);
        Assert.NotEmpty(result.Errors);
    }

    [Fact]
    public void AgencyAdminNeedsAgenciesExceptForTheInitialCompanyAdmin()
    {
        var companyId = Guid.NewGuid();

        Assert.False(StaffAccountValidator.ValidateAgencyAdminScope(companyId, []).IsValid);
        Assert.True(StaffAccountValidator.ValidateAgencyAdminScope(companyId, [], allowNoAgencies: true).IsValid);
        Assert.False(StaffAccountValidator.ValidateAgencyAdminScope(companyId, [Guid.Empty]).IsValid);
        Assert.True(StaffAccountValidator.ValidateAgencyAdminScope(companyId, [Guid.NewGuid(), Guid.NewGuid()]).IsValid);
        var agencyId = Guid.NewGuid();
        Assert.False(StaffAccountValidator.ValidateAgencyAdminScope(companyId, [agencyId, agencyId]).IsValid);
        Assert.False(StaffAccountValidator.ValidateAgencyAdminScope(Guid.Empty, [Guid.NewGuid()]).IsValid);
        Assert.True(StaffAccountValidator.ValidateAgentScope(companyId, Guid.NewGuid()).IsValid);
        Assert.False(StaffAccountValidator.ValidateAgentScope(companyId, Guid.Empty).IsValid);
    }

    [Fact]
    public void OnlyAgencyAdminAndAgentAreManageableStaffRoles()
    {
        Assert.True(StaffAccountValidator.IsManageableStaffRole(IdentityRoles.AgencyAdmin));
        Assert.True(StaffAccountValidator.IsManageableStaffRole(IdentityRoles.Agent));
        Assert.False(StaffAccountValidator.IsManageableStaffRole(IdentityRoles.SuperAdmin));
        Assert.False(StaffAccountValidator.IsManageableStaffRole(IdentityRoles.Passenger));
    }

    private static StaffAccountDetails ValidDetails(string? Dni, string Email = "user@example.test", string Phone = "987654321") =>
        new("Ana María", "Quispe Huamán", Dni, Email, Phone);
}
