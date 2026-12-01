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

    public static TheoryData<string?> EmptyOrWhiteSpaceValues => new()
    {
        null,
        string.Empty,
        " ",
        "   "
    };

    [Theory]
    [MemberData(nameof(EmptyOrWhiteSpaceValues))]
    public void CreateUser_RejectsMissingEmail(string? email)
    {
        var exception = Assert.Throws<ArgumentException>(() => User.Create(
            email!,
            "ana.silva",
            "Ana Silva",
            "v1.hash",
            "America/Sao_Paulo",
            DateTimeOffset.UtcNow));

        Assert.Equal("email", exception.ParamName);
    }

    [Fact]
    public void CreateUser_RejectsInvalidEmailFormat()
    {
        var exception = Assert.Throws<ArgumentException>(() => User.Create(
            "ana-at-example.com",
            "ana.silva",
            "Ana Silva",
            "v1.hash",
            "America/Sao_Paulo",
            DateTimeOffset.UtcNow));

        Assert.Equal("email", exception.ParamName);
    }

    [Theory]
    [MemberData(nameof(EmptyOrWhiteSpaceValues))]
    public void CreateUser_RejectsMissingUsername(string? username)
    {
        var exception = Assert.Throws<ArgumentException>(() => User.Create(
            "ana@example.com",
            username!,
            "Ana Silva",
            "v1.hash",
            "America/Sao_Paulo",
            DateTimeOffset.UtcNow));

        Assert.Equal("username", exception.ParamName);
    }

    [Fact]
    public void CreateUser_RejectsInvalidUsernameFormat()
    {
        var exception = Assert.Throws<ArgumentException>(() => User.Create(
            "ana@example.com",
            "ana silva",
            "Ana Silva",
            "v1.hash",
            "America/Sao_Paulo",
            DateTimeOffset.UtcNow));

        Assert.Equal("username", exception.ParamName);
    }

    [Fact]
    public void CreateUser_RejectsUsernameWithHyphen()
    {
        var exception = Assert.Throws<ArgumentException>(() => User.Create(
            "ana@example.com",
            "ana-silva",
            "Ana Silva",
            "v1.hash",
            "America/Sao_Paulo",
            DateTimeOffset.UtcNow));

        Assert.Equal("username", exception.ParamName);
    }

    [Theory]
    [MemberData(nameof(EmptyOrWhiteSpaceValues))]
    public void CreateUser_RejectsMissingDisplayName(string? displayName)
    {
        var exception = Assert.Throws<ArgumentException>(() => User.Create(
            "ana@example.com",
            "ana.silva",
            displayName!,
            "v1.hash",
            "America/Sao_Paulo",
            DateTimeOffset.UtcNow));

        Assert.Equal("displayName", exception.ParamName);
    }

    [Theory]
    [MemberData(nameof(EmptyOrWhiteSpaceValues))]
    public void CreateUser_RejectsMissingPasswordHash(string? passwordHash)
    {
        var exception = Assert.Throws<ArgumentException>(() => User.Create(
            "ana@example.com",
            "ana.silva",
            "Ana Silva",
            passwordHash!,
            "America/Sao_Paulo",
            DateTimeOffset.UtcNow));

        Assert.Equal("passwordHash", exception.ParamName);
    }

    [Theory]
    [MemberData(nameof(EmptyOrWhiteSpaceValues))]
    public void CreateUser_RejectsMissingTimeZoneId(string? timeZoneId)
    {
        var exception = Assert.Throws<ArgumentException>(() => User.Create(
            "ana@example.com",
            "ana.silva",
            "Ana Silva",
            "v1.hash",
            timeZoneId!,
            DateTimeOffset.UtcNow));

        Assert.Equal("timeZoneId", exception.ParamName);
    }

    [Fact]
    public void CreateUser_RejectsInvalidTimeZoneId()
    {
        var exception = Assert.Throws<ArgumentException>(() => User.Create(
            "ana@example.com",
            "ana.silva",
            "Ana Silva",
            "v1.hash",
            "Invalid/Timezone",
            DateTimeOffset.UtcNow));

        Assert.Equal("timeZoneId", exception.ParamName);
    }

    [Fact]
    public void UpdateProfile_UpdatesEditableFieldsAndUpdatedAtInUtc()
    {
        var createdAt = new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
        var updatedAt = new DateTimeOffset(2026, 12, 1, 21, 30, 0, TimeSpan.FromHours(-3));
        var user = User.Create(
            "ana@example.com",
            "ana.silva",
            "Ana Silva",
            "v1.hash",
            "America/Sao_Paulo",
            createdAt);

        user.UpdateProfile("  Ana Silva Souza  ", "  America/New_York  ", updatedAt);

        Assert.Equal("Ana Silva Souza", user.DisplayName);
        Assert.Equal("America/New_York", user.TimeZoneId);
        Assert.Equal(createdAt.UtcDateTime, user.CreatedAt);
        Assert.Equal(updatedAt.UtcDateTime, user.UpdatedAt);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public void UpdateProfile_RejectsInvalidDisplayName(string displayName)
    {
        var user = User.Create(
            "ana@example.com",
            "ana.silva",
            "Ana Silva",
            "v1.hash",
            "America/Sao_Paulo",
            DateTimeOffset.UtcNow);

        var exception = Assert.Throws<ArgumentException>(() => user.UpdateProfile(
            displayName,
            "America/Sao_Paulo",
            DateTimeOffset.UtcNow));

        Assert.Equal("displayName", exception.ParamName);
    }

    [Fact]
    public void UpdateProfile_RejectsInvalidTimeZoneId()
    {
        var user = User.Create(
            "ana@example.com",
            "ana.silva",
            "Ana Silva",
            "v1.hash",
            "America/Sao_Paulo",
            DateTimeOffset.UtcNow);

        var exception = Assert.Throws<ArgumentException>(() => user.UpdateProfile(
            "Ana Silva",
            "Invalid/Timezone",
            DateTimeOffset.UtcNow));

        Assert.Equal("timeZoneId", exception.ParamName);
    }
}
