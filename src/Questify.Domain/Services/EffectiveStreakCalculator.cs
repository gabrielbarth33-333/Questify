namespace Questify.Domain.Services;

public static class EffectiveStreakCalculator
{
    public static int Calculate(
        int currentStreak,
        DateOnly? lastActiveDate,
        DateOnly today)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(currentStreak);

        if (lastActiveDate is null)
        {
            return 0;
        }

        if (lastActiveDate > today)
        {
            throw new ArgumentOutOfRangeException(nameof(lastActiveDate));
        }

        return lastActiveDate.Value < today.AddDays(-1)
            ? 0
            : currentStreak;
    }
}
