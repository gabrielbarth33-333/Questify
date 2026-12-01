using Questify.Domain.Services;

namespace Questify.Domain.Entities;

public sealed class UserProgress
{
    private UserProgress()
    {
        UserId = Guid.Empty;
        TotalXp = 0L;
        Level = 1;
        CurrentStreak = 0;
        LongestStreak = 0;
        LastActiveDate = null;
        UpdatedAt = DateTime.UnixEpoch;
    }

    public Guid UserId { get; private set; }

    public long TotalXp { get; private set; }

    public int Level { get; private set; }

    public int CurrentStreak { get; private set; }

    public int LongestStreak { get; private set; }

    public DateOnly? LastActiveDate { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public static UserProgress Create(Guid userId, DateTimeOffset now)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User id is required.", nameof(userId));
        }

        var utcNow = now.UtcDateTime;

        return new UserProgress
        {
            UserId = userId,
            TotalXp = 0L,
            Level = 1,
            CurrentStreak = 0,
            LongestStreak = 0,
            LastActiveDate = null,
            UpdatedAt = utcNow
        };
    }

    public ProgressUpdateResult AddXp(int amount, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);

        if (amount > 0 && TotalXp > long.MaxValue - amount)
        {
            throw new OverflowException("Adding the requested XP would overflow the total.");
        }

        var previousTotalXp = TotalXp;
        var previousLevel = Level;
        var currentTotalXp = previousTotalXp + amount;
        var calculatedLevel = LevelCalculator.Calculate(currentTotalXp).Level;
        var currentLevel = Math.Max(previousLevel, calculatedLevel);

        TotalXp = currentTotalXp;
        Level = currentLevel;
        UpdatedAt = now.UtcDateTime;

        return new ProgressUpdateResult(
            previousTotalXp,
            currentTotalXp,
            previousLevel,
            currentLevel,
            currentLevel > previousLevel);
    }

    public void RegisterActivityDay(DateOnly activityDate)
    {
        if (LastActiveDate is { } lastActiveDate)
        {
            if (activityDate <= lastActiveDate)
            {
                return;
            }

            CurrentStreak = lastActiveDate.DayNumber == activityDate.DayNumber - 1
                ? CurrentStreak + 1
                : 1;
        }
        else
        {
            CurrentStreak = 1;
        }

        LastActiveDate = activityDate;
        LongestStreak = Math.Max(LongestStreak, CurrentStreak);
    }
}
