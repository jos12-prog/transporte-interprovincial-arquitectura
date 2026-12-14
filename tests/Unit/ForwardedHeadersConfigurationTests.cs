using TransportPlatform.Host;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class ForwardedHeadersConfigurationTests
{
    [Theory]
    [InlineData(null, 1)]
    [InlineData("", 1)]
    [InlineData("1", 1)]
    [InlineData("3", 3)]
    public void ParsesValidForwardLimits(string? value, int expected) =>
        Assert.Equal(expected, ForwardedHeadersConfiguration.ParseForwardLimit(value));

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("many")]
    public void RejectsInvalidForwardLimits(string value) =>
        Assert.Throws<InvalidOperationException>(() => ForwardedHeadersConfiguration.ParseForwardLimit(value));
}
