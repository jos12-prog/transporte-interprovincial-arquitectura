using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TransportPlatform.Modules.CompaniesAgencies.Infrastructure.Persistence;
using TransportPlatform.Modules.IdentityAccess.Application.Models;
using TransportPlatform.Modules.IdentityAccess.Application.UseCases;
using TransportPlatform.Modules.IdentityAccess.Application.Contracts;
using TransportPlatform.Modules.IdentityAccess.Infrastructure.Persistence;
using TransportPlatform.Shared.Contracts.Administration;
using TransportPlatform.Shared.Contracts.Companies;
using TransportPlatform.Shared.Contracts.Modules;

namespace TransportPlatform.Host;

public sealed class StaffAccountsCoordinator(
    CompaniesAgenciesDbContext companiesDb,
    IdentityAccessDbContext identityDb,
    ICompaniesAgenciesAdminApi companies,
    IUserRepository users,
    CreateStaffAccountUseCase createStaffAccount) : IStaffAccountsCoordinator
{
    public async Task<CompanyWithInitialAdministratorResult> CreateCompanyAsync(
        SaveCompanyRequest company,
        InitialAgencyAdministratorRequest? initialAdministrator,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await BeginSharedTransactionAsync(cancellationToken);
        try
        {
            var createdCompany = await companies.CreateCompanyAsync(company, cancellationToken);
            Guid? administratorId = null;
            string? temporaryPassword = null;
            if (initialAdministrator is not null)
            {
                var result = await createStaffAccount.ExecuteAsync(new CreateStaffAccountCommand(
                    new StaffAccountDetails(
                        initialAdministrator.FirstNames ?? string.Empty,
                        initialAdministrator.LastNames ?? string.Empty,
                        initialAdministrator.Dni,
                        initialAdministrator.Email ?? string.Empty,
                        initialAdministrator.PhoneNumber ?? string.Empty),
                    "agency_admin", createdCompany.CompanyId, Array.Empty<Guid>(), AllowNoAgencies: true), cancellationToken);
                if (!result.Succeeded)
                {
                    var code = result.Failure == IdentityFailure.Conflict ? "CONFLICT" : "INVALID_INPUT";
                    throw new StaffProvisioningException(code, result.Detail ?? "Los datos del administrador inicial no son válidos.");
                }
                administratorId = result.Value!.User.Id;
                temporaryPassword = result.Value.TemporaryPassword;
            }

            await transaction.CommitAsync(cancellationToken);
            return new(createdCompany, administratorId, temporaryPassword);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
        finally
        {
            await identityDb.Database.UseTransactionAsync((System.Data.Common.DbTransaction?)null, cancellationToken);
        }
    }

    public async Task<AgencyAdminDto?> CreateAgencyAsync(Guid companyId, SaveAgencyRequest agency,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await BeginSharedTransactionAsync(cancellationToken);
        try
        {
            var createdAgency = await companies.CreateAgencyAsync(companyId, agency, cancellationToken);
            if (createdAgency is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return null;
            }

            var administrators = await users.ListStaffAsync("agency_admin", companyId, null, cancellationToken);
            foreach (var administrator in administrators.Where(user => user.IsActive))
            {
                administrator.AssignAgency(companyId, createdAgency.AgencyId);
                await users.SaveAsync(administrator, cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return createdAgency;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
        finally
        {
            await identityDb.Database.UseTransactionAsync((System.Data.Common.DbTransaction?)null, cancellationToken);
        }
    }

    private async Task<IDbContextTransaction> BeginSharedTransactionAsync(CancellationToken cancellationToken)
    {
        identityDb.Database.SetDbConnection(companiesDb.Database.GetDbConnection());
        await companiesDb.Database.OpenConnectionAsync(cancellationToken);
        var transaction = await companiesDb.Database.BeginTransactionAsync(cancellationToken);
        await identityDb.Database.UseTransactionAsync(transaction.GetDbTransaction(), cancellationToken);
        return transaction;
    }
}
