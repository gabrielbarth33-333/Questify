using Questify.Domain.Entities;
using Xunit;

namespace Questify.UnitTests.Domain;

public sealed class UserTests
{
    [Fact]
    public void CreateUser_NormalizesIdentityAndCreatesInitialState()
    {
        var now = new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
        var user = User.Create(
            "ANA@EXAMPLE.COM",
            "Ana.Silva",
            "Ana Silva",
            "v1.hash",
            "America/Sao_Paulo",
            now);

        Assert.Equal("ana@example.com", user.Email);
        Assert.Equal("ana.silva", user.Username);
        Assert.Equal("Ana Silva", user.DisplayName);
        Assert.Equal("v1.hash", user.PasswordHash);
        Assert.Equal("America/Sao_Paulo", user.TimeZoneId);
        Assert.Equal(now.UtcDateTime, user.CreatedAt);
        Assert.Equal(now.UtcDateTime, user.UpdatedAt);
    }
}
