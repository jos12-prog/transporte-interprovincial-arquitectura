using TransportPlatform.Host;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class RedisRateLimitPoliciesTests
{
    [Theory]
    [InlineData("login-by-ip", "198.51.100.10", "ratelimit:login-by-ip:198.51.100.10")]
    [InlineData("mercadopago-webhook", "203.0.113.8", "ratelimit:mercadopago-webhook:203.0.113.8")]
    [InlineData("assistant-by-ip", "2001:db8::1", "ratelimit:assistant-by-ip:2001:db8::1")]
    public void CreatePartitionKeyIncludesPolicyAndClientIp(string policy, string ip, string expected)
    {
        Assert.Equal(expected, RedisRateLimitPolicies.CreatePartitionKey(policy, ip));
    }

    [Fact]
    public void CreatePartitionKeyUsesUnknownWhenClientIpIsMissing()
    {
        Assert.Equal("ratelimit:login-by-ip:unknown", RedisRateLimitPolicies.CreatePartitionKey("login-by-ip", null));
    }

    [Fact]
    public void CreatePartitionRejectsUnknownPolicy()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RedisRateLimitPolicies.CreatePartition("unknown", "127.0.0.1", null!));
    }
}
