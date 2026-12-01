using TransportPlatform.Modules.IdentityAccess.Infrastructure.Security;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class TemporaryPasswordGeneratorTests
{
    [Fact]
    public void GeneratesTwelveCharactersFromTheConfiguredAlphabetWithRequiredCharacterKinds()
    {
        var password = new TemporaryPasswordGenerator().Generate();

        Assert.Equal(12, password.Length);
        Assert.Contains(password, char.IsUpper);
        Assert.Contains(password, char.IsLower);
        Assert.Contains(password, char.IsDigit);
        Assert.Contains(password, character => "!@#$%*+-_?".Contains(character));
        Assert.All(password, character => Assert.Contains(character,
            "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789!@#$%*+-_?"));
    }

    [Fact]
    public void GeneratesDifferentValuesAcrossCalls()
    {
        var generator = new TemporaryPasswordGenerator();
        var values = Enumerable.Range(0, 10).Select(_ => generator.Generate()).ToArray();

        Assert.Equal(values.Length, values.Distinct(StringComparer.Ordinal).Count());
    }
}
