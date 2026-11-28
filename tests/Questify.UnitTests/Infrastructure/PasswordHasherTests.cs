using Questify.Infrastructure.Authentication;
using Xunit;

namespace Questify.UnitTests.Infrastructure;

public sealed class PasswordHasherTests
{
    [Fact]
    public void HashingSamePasswordTwiceProducesDifferentHashes()
    {
        var hasher = new PasswordHasher();

        var first = hasher.Hash("senha-forte-123");
        var second = hasher.Hash("senha-forte-123");

        Assert.NotEqual(first, second);
        var parts = first.Split('.', StringSplitOptions.None);
        Assert.Equal(4, parts.Length);
        Assert.Equal("v1", parts[0]);
        Assert.Equal("600000", parts[1]);
        Assert.True(hasher.Verify("senha-forte-123", first));
        Assert.False(hasher.Verify("senha-errada", first));
    }

    [Theory]
    [InlineData("")]
    [InlineData("invalid")]
    [InlineData("v1.bad")]
    [InlineData("v2.600000.c2FsdA==.aGFzaA==")]
    [InlineData("v1.abc.c2FsdA==.aGFzaA==")]
    [InlineData("v1.0.c2FsdA==.aGFzaA==")]
    [InlineData("v1.-1.c2FsdA==.aGFzaA==")]
    [InlineData("v1.599999.AQIDBAUGBwgJCgsMDQ4PEA==.AQIDBAUGBwgJCgsMDQ4PEBESExQVFhcYGRobHB0eHyA=")]
    [InlineData("v1.1000001.c2FsdA==.aGFzaA==")]
    [InlineData("v1.600000.invalid-base64.aGFzaA==")]
    [InlineData("v1.600000.c2FsdA==.invalid-base64")]
    [InlineData("v1.600000.AQIDBAUGBwgJCgsMDQ4=.AQIDBAUGBwgJCgsMDQ4PEBESExQVFhcYGRobHB0e")]
    [InlineData("v1.600000.AQIDBAUGBwgJCgsMDQ4PEBE=.AQIDBAUGBwgJCgsMDQ4PEBESExQVFhcYGRobHB0e")]
    [InlineData("v1.600000.AQIDBAUGBwgJCgsMDQ4PEA==.AQIDBAUGBwgJCgsMDQ4PEBESExQVFhcYGRobHB0=")]
    [InlineData("v1.600000.AQIDBAUGBwgJCgsMDQ4PEA==.AQIDBAUGBwgJCgsMDQ4PEBESExQVFhcYGRobHB0eHyA=")]
    public void VerifyInvalidEncodedHashReturnsFalse(string encodedHash)
    {
        Assert.False(new PasswordHasher().Verify("senha", encodedHash));
    }
}
