using Npgsql;
using TransportPlatform.Host;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class PostgresPoolConfigurationTests
{
    private const string ConnectionString = "Host=localhost;Database=transport;Username=test;Password=test";

    [Theory]
    [InlineData(null, 40)]
    [InlineData("40", 40)]
    [InlineData("25", 25)]
    public void AppliesConfiguredMaximumPoolSize(string? configuredSize, int expected)
    {
        var result = new NpgsqlConnectionStringBuilder(PostgresPoolConfiguration.WithMaximumPoolSize(ConnectionString, configuredSize));
        Assert.Equal(expected, result.MaxPoolSize);
    }

    [Fact]
    public void ThreeDefaultReplicaPoolsTotalOneHundredTwentyConnections()
    {
        var maximumConnectionsPerInstance = new NpgsqlConnectionStringBuilder(
            PostgresPoolConfiguration.WithMaximumPoolSize(ConnectionString, null)).MaxPoolSize;
        Assert.Equal(120, maximumConnectionsPerInstance * 3);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("many")]
    public void RejectsInvalidPoolSize(string configuredSize) =>
        Assert.Throws<InvalidOperationException>(() =>
            PostgresPoolConfiguration.WithMaximumPoolSize(ConnectionString, configuredSize));
}
