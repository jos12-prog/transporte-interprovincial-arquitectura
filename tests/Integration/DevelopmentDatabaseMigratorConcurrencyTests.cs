using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;
using TransportPlatform.Host;
using TransportPlatform.Modules.CompaniesAgencies.Infrastructure.Persistence;
using TransportPlatform.Modules.TransportScheduling.Infrastructure.Persistence;
using Xunit;

namespace TransportPlatform.Integration.Tests;

[Collection(HostIntegrationCollection.Name)]
public sealed class DevelopmentDatabaseMigratorConcurrencyTests
{
    [Fact]
    public async Task AdvisoryLockKeepsConnectionOpenForEntireSuccessfulAction()
    {
        await using var postgres = new PostgreSqlBuilder()
            .WithImage("postgres:16")
            .WithDatabase("lock_success")
            .WithUsername("test")
            .WithPassword("test-password")
            .Build();
        await postgres.StartAsync();
        await using var connection = new NpgsqlConnection(postgres.GetConnectionString());
        var openDuringAction = false;

        await PostgresAdvisoryLock.ExecuteAsync(connection, _ =>
        {
            openDuringAction = connection.State == System.Data.ConnectionState.Open;
            return Task.CompletedTask;
        });

        Assert.True(openDuringAction);
        Assert.Equal(System.Data.ConnectionState.Closed, connection.State);
    }

    [Fact]
    public async Task ConcurrentHostsSerializeInitializationAndSeedOnlyOnce()
    {
        await using var postgres = new PostgreSqlBuilder()
            .WithImage("postgres:16")
            .WithDatabase("concurrent_init")
            .WithUsername("test")
            .WithPassword("test-password")
            .Build();
        await postgres.StartAsync();
        var settings = TestSettings(postgres);

        using var firstFactory = new IntegrationWebApplicationFactory(settings);
        using var secondFactory = new IntegrationWebApplicationFactory(settings);
        var firstClientTask = Task.Run(firstFactory.CreateClient);
        var secondClientTask = Task.Run(secondFactory.CreateClient);
        using var firstClient = await firstClientTask;
        using var secondClient = await secondClientTask;

        // Ambos hosts terminaron de arrancar (la migración corre antes de aceptar solicitudes).
        // No se usa /health: esta prueba no levanta Redis ni RabbitMQ, así que /health respondería 503.
        Assert.NotNull(firstClient.BaseAddress);
        Assert.NotNull(secondClient.BaseAddress);

        await using var scope = firstFactory.Services.CreateAsyncScope();
        var companies = scope.ServiceProvider.GetRequiredService<CompaniesAgenciesDbContext>();
        var scheduling = scope.ServiceProvider.GetRequiredService<TransportSchedulingDbContext>();
        Assert.Equal(2, await companies.Companies.CountAsync());
        Assert.Equal(6, await companies.Agencies.CountAsync());
        Assert.Equal(34, await scheduling.Routes.CountAsync());
        Assert.Equal(238, await scheduling.Trips.CountAsync());
    }

    [Fact]
    public async Task AdvisoryLockIsReleasedWhenInitializationActionThrows()
    {
        await using var postgres = new PostgreSqlBuilder()
            .WithImage("postgres:16")
            .WithDatabase("lock_release")
            .WithUsername("test")
            .WithPassword("test-password")
            .Build();
        await postgres.StartAsync();
        await using var firstConnection = new NpgsqlConnection(postgres.GetConnectionString());
        await using var secondConnection = new NpgsqlConnection(postgres.GetConnectionString());

        await Assert.ThrowsAsync<InvalidOperationException>(() => PostgresAdvisoryLock.ExecuteAsync(
            firstConnection,
            _ =>
            {
                Assert.Equal(System.Data.ConnectionState.Open, firstConnection.State);
                return Task.FromException(new InvalidOperationException("simulated initialization failure"));
            }));

        var entered = false;
        await PostgresAdvisoryLock.ExecuteAsync(secondConnection, _ =>
        {
            entered = true;
            return Task.CompletedTask;
        });
        Assert.True(entered);
    }

    [Fact]
    public async Task AdvisoryLockKeepsConnectionOpenAndReleasesAfterCancellation()
    {
        await using var postgres = new PostgreSqlBuilder()
            .WithImage("postgres:16")
            .WithDatabase("lock_cancel")
            .WithUsername("test")
            .WithPassword("test-password")
            .Build();
        await postgres.StartAsync();
        await using var firstConnection = new NpgsqlConnection(postgres.GetConnectionString());
        await using var secondConnection = new NpgsqlConnection(postgres.GetConnectionString());
        using var cancellation = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => PostgresAdvisoryLock.ExecuteAsync(
            firstConnection,
            async token =>
            {
                Assert.Equal(System.Data.ConnectionState.Open, firstConnection.State);
                cancellation.Cancel();
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            },
            cancellation.Token));

        var entered = false;
        await PostgresAdvisoryLock.ExecuteAsync(secondConnection, _ =>
        {
            entered = true;
            return Task.CompletedTask;
        });
        Assert.True(entered);
    }

    private static Dictionary<string, string?> TestSettings(PostgreSqlContainer postgres)
    {
        return new Dictionary<string, string?>
        {
            ["POSTGRES_CONNECTION_STRING"] = postgres.GetConnectionString(),
            ["POSTGRES_HOST"] = postgres.Hostname,
            ["POSTGRES_PORT"] = postgres.GetMappedPublicPort(5432).ToString(),
            ["RABBITMQ_HOST"] = "127.0.0.1",
            ["RABBITMQ_PORT"] = "1",
            ["REDIS_HOST"] = "127.0.0.1",
            ["REDIS_PORT"] = "1",
            ["ASSISTANT_PROVIDER"] = "Fake",
            ["JWT_ISSUER"] = "migrator-concurrency-tests"
        };
    }
}
