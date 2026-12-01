using TransportPlatform.Modules.IdentityAccess.Application.Contracts;
using TransportPlatform.Modules.IdentityAccess.Application.Models;
using TransportPlatform.Modules.IdentityAccess.Application.UseCases;
using TransportPlatform.Modules.IdentityAccess.Application.Validation;
using TransportPlatform.Modules.IdentityAccess.Domain.Entities;
using TransportPlatform.Modules.IdentityAccess.Domain.Roles;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class StaffAccountUseCaseTests
{
    private static readonly Guid CompanyId = Guid.NewGuid();

    [Fact]
    public async Task CreateStaffAccountReturnsOneTimePasswordAndStoresOnlyItsHash()
    {
        var agencyId = Guid.NewGuid();
        var users = new FakeUsers();
        var useCase = CreateStaffUseCase(users, [ActiveAgency(agencyId)]);

        var result = await useCase.ExecuteAsync(CreateCommand(IdentityRoles.Agent, [agencyId]));

        Assert.True(result.Succeeded);
        Assert.Equal("TempPass123!", result.Value!.TemporaryPassword);
        var user = Assert.Single(users.Users);
        Assert.Equal("hashed:TempPass123!", user.PasswordHash);
        Assert.True(user.MustChangePassword);
        Assert.Equal(CompanyId, user.CompanyId);
        Assert.Equal(IdentityRoles.Agent, user.Role);
        Assert.Equal(agencyId, Assert.Single(user.AgencyAssignments).AgencyId);
        Assert.Null(result.Value.User.Dni);
    }

    [Fact]
    public async Task CreateInitialAgencyAdminCanStartWithoutAgencyAssignments()
    {
        var users = new FakeUsers();
        var result = await CreateStaffUseCase(users, [])
            .ExecuteAsync(CreateCommand(IdentityRoles.AgencyAdmin, [], allowNoAgencies: true));

        Assert.True(result.Succeeded);
        var user = Assert.Single(users.Users);
        Assert.Equal(CompanyId, user.CompanyId);
        Assert.Empty(user.AgencyAssignments);
    }

    [Fact]
    public async Task CreateRejectsInvalidDetailsDuplicateEmailAndAgencyFromAnotherCompany()
    {
        var agencyId = Guid.NewGuid();
        var users = new FakeUsers();
        var useCase = CreateStaffUseCase(users, [ActiveAgency(agencyId)]);
        var command = CreateCommand(IdentityRoles.Agent, [agencyId]);

        var invalid = await useCase.ExecuteAsync(command with { Details = command.Details with { PhoneNumber = "887654321" } });
        Assert.Equal(IdentityFailure.InvalidInput, invalid.Failure);

        users.Duplicate = true;
        var duplicate = await useCase.ExecuteAsync(command);
        Assert.Equal(IdentityFailure.Conflict, duplicate.Failure);
        users.Duplicate = false;

        var foreignAgency = Guid.NewGuid();
        var foreign = CreateStaffUseCase(users, [ActiveAgency(foreignAgency, Guid.NewGuid())]);
        var outsideCompany = await foreign.ExecuteAsync(CreateCommand(IdentityRoles.Agent, [foreignAgency]));
        Assert.Equal(IdentityFailure.InvalidInput, outsideCompany.Failure);
        Assert.Empty(users.Users);
    }

    [Fact]
    public async Task UpdatePreservesRoleAndCompanyAndReplacesAssignments()
    {
        var oldAgency = Guid.NewGuid();
        var newAgency = Guid.NewGuid();
        var user = CreateUser(IdentityRoles.AgencyAdmin, [oldAgency]);
        var users = new FakeUsers(user);
        var useCase = new UpdateStaffAccountUseCase(users,
            new FakeAgencyDirectory([ActiveAgency(newAgency)]));

        var command = new UpdateStaffAccountCommand(user.Id, ValidDetails with { FirstNames = "Rosa" },
            CompanyId, [newAgency]);
        var result = await useCase.ExecuteAsync(command);

        Assert.True(result.Succeeded);
        Assert.Equal(IdentityRoles.AgencyAdmin, user.Role);
        Assert.Equal(CompanyId, user.CompanyId);
        Assert.Equal("Rosa", user.FirstNames);
        Assert.Equal(newAgency, Assert.Single(user.AgencyAssignments).AgencyId);
    }

    [Fact]
    public async Task UpdateRejectsCompanyChangeAndReturnsNotFoundForMissingUser()
    {
        var agencyId = Guid.NewGuid();
        var user = CreateUser(IdentityRoles.Agent, [agencyId]);
        var useCase = new UpdateStaffAccountUseCase(new FakeUsers(user),
            new FakeAgencyDirectory([ActiveAgency(agencyId)]));
        var command = new UpdateStaffAccountCommand(user.Id, ValidDetails, Guid.NewGuid(), [agencyId]);

        Assert.Equal(IdentityFailure.InvalidInput, (await useCase.ExecuteAsync(command)).Failure);
        Assert.Equal(IdentityFailure.NotFound, (await useCase.ExecuteAsync(command with { UserId = Guid.NewGuid(), CompanyId = CompanyId })).Failure);
    }

    [Fact]
    public async Task ResetPasswordAndActivationUpdatePersistedAccountState()
    {
        var user = CreateUser(IdentityRoles.Agent, [Guid.NewGuid()]);
        var users = new FakeUsers(user);
        var reset = new ResetStaffPasswordUseCase(users, new FakeHasher(), new FakePasswordGenerator());
        var temporary = await reset.ExecuteAsync(user.Id);

        Assert.Equal("TempPass123!", temporary.Value!.TemporaryPassword);
        Assert.True(user.MustChangePassword);
        Assert.Equal("hashed:TempPass123!", user.PasswordHash);

        var activation = await new SetStaffAccountActiveUseCase(users).ExecuteAsync(user.Id, false);
        Assert.False(activation.Value!.IsActive);
        Assert.Equal(IdentityFailure.NotFound, (await reset.ExecuteAsync(Guid.NewGuid())).Failure);
    }

    [Fact]
    public async Task ChangePasswordVerifiesCurrentPolicyHashesAndClearsRequiredFlag()
    {
        var user = CreateUser(IdentityRoles.Agent, [Guid.NewGuid()]);
        user.SetTemporaryPasswordHash("hashed:TempPass123!");
        var users = new FakeUsers(user);
        var useCase = new ChangePasswordUseCase(users, new FakeHasher());

        var wrongCurrent = await useCase.ExecuteAsync(user.Id,
            new ChangePasswordCommand("wrong", "NewPass123!"));
        Assert.Equal(IdentityFailure.InvalidCredentials, wrongCurrent.Failure);

        var invalidPolicy = await useCase.ExecuteAsync(user.Id,
            new ChangePasswordCommand("TempPass123!", "short"));
        Assert.Equal(IdentityFailure.InvalidInput, invalidPolicy.Failure);

        var changed = await useCase.ExecuteAsync(user.Id,
            new ChangePasswordCommand("TempPass123!", "NewPass123!"));
        Assert.True(changed.Succeeded);
        Assert.Equal("hashed:NewPass123!", user.PasswordHash);
        Assert.False(user.MustChangePassword);
    }

    [Fact]
    public async Task ForcedPasswordChangeAllowsOnlyMeAndChangePasswordPaths()
    {
        var user = CreateUser(IdentityRoles.AgencyAdmin, []);
        user.SetTemporaryPasswordHash("hashed:TempPass123!");
        var useCase = new CheckAuthenticatedUserAccessUseCase(new FakeUsers(user));

        Assert.True((await useCase.ExecuteAsync(user.Id, "/api/v1/auth/me")).Allowed);
        Assert.True((await useCase.ExecuteAsync(user.Id, "/api/v1/auth/change-password")).Allowed);
        var denied = await useCase.ExecuteAsync(user.Id, "/api/v1/admin/staff-users");
        Assert.False(denied.Allowed);
        Assert.Equal("PASSWORD_CHANGE_REQUIRED", denied.Code);
    }

    [Fact]
    public async Task InactiveAccountIsDeniedEvenOnPasswordChangeExemptions()
    {
        var user = CreateUser(IdentityRoles.AgencyAdmin, []);
        user.SetActive(false);
        var useCase = new CheckAuthenticatedUserAccessUseCase(new FakeUsers(user));

        var decision = await useCase.ExecuteAsync(user.Id, "/api/v1/auth/me");

        Assert.False(decision.Allowed);
        Assert.Equal("ACCOUNT_INACTIVE", decision.Code);
    }

    [Fact]
    public async Task ListStaffAccountsUsesRoleCompanyAndAgencyFilters()
    {
        var agencyId = Guid.NewGuid();
        var admin = CreateUser(IdentityRoles.AgencyAdmin, [agencyId]);
        var agent = CreateUser(IdentityRoles.Agent, [agencyId]);
        var useCase = new ListStaffAccountsUseCase(new FakeUsers(admin, agent));

        var list = await useCase.ExecuteAsync(new StaffAccountQuery(IdentityRoles.Agent, CompanyId, agencyId));

        Assert.Equal(IdentityRoles.Agent, Assert.Single(list).Role);
    }

    private static CreateStaffAccountUseCase CreateStaffUseCase(FakeUsers users, IReadOnlyList<StaffAgencyScope> scope) =>
        new(users, new FakeHasher(), new FakePasswordGenerator(), new FakeAgencyDirectory(scope));

    private static CreateStaffAccountCommand CreateCommand(string role, IReadOnlyCollection<Guid> agencyIds,
        bool allowNoAgencies = false) => new(ValidDetails, role, CompanyId, agencyIds, allowNoAgencies);

    private static readonly StaffAccountDetails ValidDetails = new("Ana María", "Quispe Huamán", null,
        "ana@example.test", "987654321");

    private static User CreateUser(string role, IReadOnlyCollection<Guid> agencyIds)
    {
        var user = new User(Guid.NewGuid(), "Ana María Quispe Huamán", null, "ANA@EXAMPLE.TEST",
            "987654321", "hashed:original", role, "Ana María", "Quispe Huamán", companyId: CompanyId);
        foreach (var agencyId in agencyIds) user.AssignAgency(CompanyId, agencyId);
        return user;
    }

    private static StaffAgencyScope ActiveAgency(Guid id, Guid? companyId = null) =>
        new(id, companyId ?? CompanyId, true, true);

    private sealed class FakeAgencyDirectory(IReadOnlyList<StaffAgencyScope> scope) : IStaffAccountAgencyDirectory
    {
        public Task<IReadOnlyList<StaffAgencyScope>> GetAgenciesAsync(IReadOnlyCollection<Guid> agencyIds, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<StaffAgencyScope>>(scope.Where(agency => agencyIds.Contains(agency.AgencyId)).ToArray());
    }

    private sealed class FakePasswordGenerator : ITemporaryPasswordGenerator
    {
        public string Generate() => "TempPass123!";
    }

    private sealed class FakeHasher : IPasswordHasher
    {
        public string Hash(User user, string password) => $"hashed:{password}";
        public bool Verify(User user, string password) => user.PasswordHash == Hash(user, password);
    }

    private sealed class FakeUsers(params User[] existing) : IUserRepository
    {
        public List<User> Users { get; } = [.. existing];
        public bool Duplicate { get; set; }

        public Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Users.SingleOrDefault(user => user.Id == id));

        public Task<User?> FindByIdentifierAsync(string normalizedIdentifier, CancellationToken cancellationToken) =>
            Task.FromResult(Users.SingleOrDefault(user => user.NormalizedEmail == normalizedIdentifier));

        public Task<bool> ExistsByEmailOrDniAsync(string normalizedEmail, string normalizedDni, CancellationToken cancellationToken) =>
            ExistsByEmailOrDniAsync(normalizedEmail, normalizedDni, null, cancellationToken);

        public Task<bool> ExistsByEmailOrDniAsync(string normalizedEmail, string? normalizedDni, Guid? exceptUserId,
            CancellationToken cancellationToken) => Task.FromResult(Duplicate || Users.Any(user => user.Id != exceptUserId &&
                (user.NormalizedEmail == normalizedEmail || (normalizedDni is not null && user.NormalizedDni == normalizedDni))));

        public Task<IReadOnlyList<User>> ListStaffAsync(string? role, Guid? companyId, Guid? agencyId,
            CancellationToken cancellationToken)
        {
            IEnumerable<User> query = Users.Where(user => StaffAccountValidator.IsManageableStaffRole(user.Role));
            if (role is not null) query = query.Where(user => user.Role == role);
            if (companyId is { } company) query = query.Where(user => user.CompanyId == company);
            if (agencyId is { } agency) query = query.Where(user => user.AgencyAssignments.Any(item => item.AgencyId == agency));
            return Task.FromResult<IReadOnlyList<User>>(query.ToArray());
        }

        public Task AddAsync(User user, CancellationToken cancellationToken) { Users.Add(user); return Task.CompletedTask; }
        public Task SaveAsync(User user, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
