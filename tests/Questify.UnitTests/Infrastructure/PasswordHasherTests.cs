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
        Assert.StartsWith("v1.", first, StringComparison.Ordinal);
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
    [InlineData("v1.1000001.c2FsdA==.aGFzaA==")]
    [InlineData("v1.600000.invalid-base64.aGFzaA==")]
    [InlineData("v1.600000.c2FsdA==.invalid-base64")]
    public void VerifyInvalidEncodedHashReturnsFalse(string encodedHash)
    {
        Assert.False(new PasswordHasher().Verify("senha", encodedHash));
    }
}
