namespace Questify.Domain.Services;

public static class LevelCalculator
{
    public const int MaxLevel = 100;

    public static LevelCalculationResult Calculate(long totalXp)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(totalXp);

        var level = 1;
        while (level < MaxLevel && XpRequiredForLevel(level + 1) <= totalXp)
        {
            level++;
        }

        var currentLevelXp = XpRequiredForLevel(level);
        var xpIntoLevel = totalXp - currentLevelXp;

        if (level == MaxLevel)
        {
            return new LevelCalculationResult(level, xpIntoLevel, null, null);
        }

        var nextLevelXp = XpRequiredForLevel(level + 1);
        var xpForNextLevel = nextLevelXp - currentLevelXp;
        var progressPercent = decimal.Round(
            (decimal)xpIntoLevel * 100m / xpForNextLevel,
            2,
            MidpointRounding.AwayFromZero);

        return new LevelCalculationResult(
            level,
            xpIntoLevel,
            xpForNextLevel,
            progressPercent);
    }

    private static long XpRequiredForLevel(int level) =>
        50L * level * (level - 1);
}
