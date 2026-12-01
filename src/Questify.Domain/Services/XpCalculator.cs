using Questify.Domain.ValueObjects;

namespace Questify.Domain.Services;

public static class XpCalculator
{
    private const decimal BaseXp = 10m;

    public static int Calculate(
        Weight weight,
        Difficulty difficulty,
        RecurrenceRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        var difficultyMultiplier = difficulty.Value switch
        {
            1 => 1.00m,
            2 => 1.25m,
            3 => 1.50m,
            4 => 1.75m,
            5 => 2.00m,
            _ => throw new ArgumentOutOfRangeException(nameof(difficulty))
        };

        var recurrenceFactor = RecurrenceStrategyResolver
            .Resolve(rule.Type)
            .XpFactor(rule);

        var rawXp = BaseXp * weight.Value * difficultyMultiplier * recurrenceFactor;
        return decimal.ToInt32(decimal.Round(
            rawXp,
            0,
            MidpointRounding.AwayFromZero));
    }
}
