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
}
