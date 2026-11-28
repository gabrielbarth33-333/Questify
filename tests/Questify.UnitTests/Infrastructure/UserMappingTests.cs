using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Questify.Domain.Entities;
using Questify.Infrastructure.Data;
using Xunit;

namespace Questify.UnitTests.Infrastructure;

public sealed class UserMappingTests
{
    [Fact]
    public void Model_MapsUsersAndProgressWithRequiredConstraints()
    {
        using var context = CreateContext();
        var model = context.GetService<IDesignTimeModel>().Model;

        var user = model.FindEntityType(typeof(User));
        var progress = model.FindEntityType(typeof(UserProgress));

        Assert.NotNull(user);
        Assert.NotNull(progress);

        Assert.Equal("users", user!.GetTableName());
        Assert.Equal("user_progress", progress!.GetTableName());

        Assert.Equal(254, user.FindProperty(nameof(User.Email))!.GetMaxLength());
        Assert.Equal(30, user.FindProperty(nameof(User.Username))!.GetMaxLength());
        Assert.Equal(60, user.FindProperty(nameof(User.DisplayName))!.GetMaxLength());
        Assert.Equal(200, user.FindProperty(nameof(User.PasswordHash))!.GetMaxLength());
        Assert.Equal(64, user.FindProperty(nameof(User.TimeZoneId))!.GetMaxLength());
        Assert.Equal("America/Sao_Paulo", user.FindProperty(nameof(User.TimeZoneId))!.GetDefaultValue());

        Assert.Contains(user.GetIndexes(), index => index.IsUnique
            && index.Properties.Select(property => property.Name).SequenceEqual([nameof(User.Email)]));
        Assert.Contains(user.GetIndexes(), index => index.IsUnique
            && index.Properties.Select(property => property.Name).SequenceEqual([nameof(User.Username)]));
        Assert.Contains(user.GetCheckConstraints(), constraint => constraint.Sql == "\"email\" = lower(\"email\")");
        Assert.Contains(user.GetCheckConstraints(), constraint => constraint.Sql == "\"username\" = lower(\"username\")");

        var relationship = progress!.GetForeignKeys().Single();
        Assert.True(relationship.IsUnique);
        Assert.Same(user, relationship.PrincipalEntityType);
        Assert.Equal(nameof(UserProgress.UserId), relationship.Properties.Single().Name);

        Assert.Null(progress.FindProperty("CreatedAt"));
        AssertNumericDefault(progress.FindProperty(nameof(UserProgress.TotalXp))!.GetDefaultValue(), 0L);
        AssertNumericDefault(progress.FindProperty(nameof(UserProgress.Level))!.GetDefaultValue(), 1L);
        AssertNumericDefault(progress.FindProperty(nameof(UserProgress.CurrentStreak))!.GetDefaultValue(), 0L);
        AssertNumericDefault(progress.FindProperty(nameof(UserProgress.LongestStreak))!.GetDefaultValue(), 0L);

        Assert.Contains(progress.GetCheckConstraints(), constraint => constraint.Sql == "\"total_xp\" >= 0");
        Assert.Contains(progress.GetCheckConstraints(), constraint => constraint.Sql == "\"level\" BETWEEN 1 AND 100");
        Assert.Contains(progress.GetCheckConstraints(), constraint => constraint.Sql == "\"current_streak\" >= 0");
        Assert.Contains(progress.GetCheckConstraints(), constraint => constraint.Sql == "\"longest_streak\" >= \"current_streak\"");
    }

    private static QuestifyDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<QuestifyDbContext>()
            .UseNpgsql("Host=localhost;Database=questify;Username=questify;Password=test")
            .Options;

        return new QuestifyDbContext(options);
    }

    private static void AssertNumericDefault(object? value, long expected)
    {
        Assert.NotNull(value);
        Assert.True(
            value is byte byteValue && byteValue == expected
            || value is int intValue && intValue == expected
            || value is long longValue && longValue == expected,
            $"Expected numeric default {expected}, actual {value}.");
    }
}
