using Questify.Domain.Entities;
using Xunit;

namespace Questify.UnitTests.Domain;

public sealed class UserProgressTests
{
    [Fact]
    public void CreateProgress_StartsAtLevelOneAndZeroXp()
    {
        var userId = Guid.NewGuid();
        var now = new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
        var progress = UserProgress.Create(userId, now);

        Assert.Equal(userId, progress.UserId);
        Assert.Equal(0L, progress.TotalXp);
        Assert.Equal(1, progress.Level);
        Assert.Equal(0, progress.CurrentStreak);
        Assert.Equal(0, progress.LongestStreak);
        Assert.Null(progress.LastActiveDate);
        Assert.Equal(now.UtcDateTime, progress.UpdatedAt);
    }

    [Fact]
    public void CreateProgress_RejectsEmptyUserId()
    {
        var exception = Assert.Throws<ArgumentException>(() => UserProgress.Create(Guid.Empty, DateTimeOffset.UtcNow));

        Assert.Equal("userId", exception.ParamName);
    }

    [Fact]
    public void TotalXp_UsesLongToMatchBigintPersistence()
    {
        Assert.Equal(typeof(long), typeof(UserProgress).GetProperty(nameof(UserProgress.TotalXp))!.PropertyType);
    }
}
