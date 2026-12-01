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

    [Fact]
    public void AddXp_UpdatesTotalXpLevelAndReportsLevelUp()
    {
        var progress = UserProgress.Create(
            Guid.NewGuid(),
            new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
        var now = new DateTimeOffset(2026, 12, 1, 15, 30, 0, TimeSpan.FromHours(-3));

        var result = progress.AddXp(100, now);

        Assert.Equal(0L, result.PreviousTotalXp);
        Assert.Equal(100L, result.CurrentTotalXp);
        Assert.Equal(1, result.PreviousLevel);
        Assert.Equal(2, result.CurrentLevel);
        Assert.True(result.LeveledUp);
        Assert.Equal(100L, progress.TotalXp);
        Assert.Equal(2, progress.Level);
        Assert.Equal(now.UtcDateTime, progress.UpdatedAt);
    }

    [Fact]
    public void AddXp_WithZeroAmountPreservesProgressAndUpdatesTimestamp()
    {
        var progress = UserProgress.Create(Guid.NewGuid(), DateTimeOffset.UtcNow);
        var now = new DateTimeOffset(2026, 12, 2, 1, 0, 0, TimeSpan.Zero);

        var result = progress.AddXp(0, now);

        Assert.Equal(0L, result.PreviousTotalXp);
        Assert.Equal(0L, result.CurrentTotalXp);
        Assert.Equal(1, result.PreviousLevel);
        Assert.Equal(1, result.CurrentLevel);
        Assert.False(result.LeveledUp);
        Assert.Equal(now.UtcDateTime, progress.UpdatedAt);
    }

    [Fact]
    public void AddXp_MultipleIncrementsReportEachPreviousAndCurrentTotal()
    {
        var progress = UserProgress.Create(Guid.NewGuid(), DateTimeOffset.UtcNow);

        var first = progress.AddXp(50, DateTimeOffset.UtcNow);
        var second = progress.AddXp(50, DateTimeOffset.UtcNow);

        Assert.Equal(0L, first.PreviousTotalXp);
        Assert.Equal(50L, first.CurrentTotalXp);
        Assert.Equal(50L, second.PreviousTotalXp);
        Assert.Equal(100L, second.CurrentTotalXp);
        Assert.Equal(2, progress.Level);
    }

    [Fact]
    public void AddXp_RejectsNegativeAmount()
    {
        var progress = UserProgress.Create(Guid.NewGuid(), DateTimeOffset.UtcNow);

        var exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => progress.AddXp(-1, DateTimeOffset.UtcNow));

        Assert.Equal("amount", exception.ParamName);
    }

    [Fact]
    public void AddXp_RejectsOverflowWithoutChangingProgress()
    {
        var progress = UserProgress.Create(Guid.NewGuid(), DateTimeOffset.UtcNow);
        OverrideProperty(progress, nameof(UserProgress.TotalXp), long.MaxValue);
        var before = progress.UpdatedAt;

        Assert.Throws<OverflowException>(() => progress.AddXp(1, DateTimeOffset.UtcNow));

        Assert.Equal(long.MaxValue, progress.TotalXp);
        Assert.Equal(1, progress.Level);
        Assert.Equal(before, progress.UpdatedAt);
    }

    [Fact]
    public void AddXp_AtMaximumLevelDoesNotLowerLevel()
    {
        var progress = UserProgress.Create(Guid.NewGuid(), DateTimeOffset.UtcNow);
        OverrideProperty(progress, nameof(UserProgress.TotalXp), long.MaxValue);
        OverrideProperty(progress, nameof(UserProgress.Level), 100);

        var result = progress.AddXp(0, DateTimeOffset.UtcNow);

        Assert.Equal(100, result.PreviousLevel);
        Assert.Equal(100, result.CurrentLevel);
        Assert.False(result.LeveledUp);
        Assert.Equal(100, progress.Level);
    }

    [Fact]
    public void RegisterActivityDay_ConsecutiveDaysIncrementCurrentAndLongest()
    {
        var progress = CreateProgress(1, 1, new DateOnly(2026, 12, 1));

        progress.RegisterActivityDay(new DateOnly(2026, 12, 2));

        Assert.Equal(2, progress.CurrentStreak);
        Assert.Equal(2, progress.LongestStreak);
        Assert.Equal(new DateOnly(2026, 12, 2), progress.LastActiveDate);
    }

    [Fact]
    public void RegisterActivityDay_IgnoresSameAndOlderDates()
    {
        var progress = CreateProgress(3, 5, new DateOnly(2026, 12, 2));

        progress.RegisterActivityDay(new DateOnly(2026, 12, 2));
        progress.RegisterActivityDay(new DateOnly(2026, 12, 1));

        Assert.Equal(3, progress.CurrentStreak);
        Assert.Equal(5, progress.LongestStreak);
        Assert.Equal(new DateOnly(2026, 12, 2), progress.LastActiveDate);
    }

    [Fact]
    public void RegisterActivityDay_AfterGapResetsCurrentStreak()
    {
        var progress = CreateProgress(4, 4, new DateOnly(2026, 12, 1));

        progress.RegisterActivityDay(new DateOnly(2026, 12, 4));

        Assert.Equal(1, progress.CurrentStreak);
        Assert.Equal(4, progress.LongestStreak);
        Assert.Equal(new DateOnly(2026, 12, 4), progress.LastActiveDate);
    }

    [Fact]
    public void RegisterActivityDay_FirstActivityStartsStreakAtOne()
    {
        var progress = UserProgress.Create(Guid.NewGuid(), DateTimeOffset.UtcNow);

        progress.RegisterActivityDay(new DateOnly(2026, 12, 1));

        Assert.Equal(1, progress.CurrentStreak);
        Assert.Equal(1, progress.LongestStreak);
        Assert.Equal(new DateOnly(2026, 12, 1), progress.LastActiveDate);
    }

    private static UserProgress CreateProgress(
        int currentStreak,
        int longestStreak,
        DateOnly? lastActiveDate)
    {
        var progress = UserProgress.Create(Guid.NewGuid(), DateTimeOffset.UtcNow);
        OverrideProperty(progress, nameof(UserProgress.CurrentStreak), currentStreak);
        OverrideProperty(progress, nameof(UserProgress.LongestStreak), longestStreak);
        OverrideProperty(progress, nameof(UserProgress.LastActiveDate), lastActiveDate);
        return progress;
    }

    private static void OverrideProperty<TValue>(object target, string propertyName, TValue value)
    {
        var property = target.GetType().GetProperty(propertyName)
            ?? throw new InvalidOperationException($"Property '{propertyName}' not found.");
        property.SetValue(target, value);
    }
}
