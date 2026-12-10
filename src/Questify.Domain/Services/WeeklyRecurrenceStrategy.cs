using Questify.Domain.Interfaces;
using Questify.Domain.ValueObjects;

namespace Questify.Domain.Services;

public sealed class WeeklyRecurrenceStrategy : IRecurrenceStrategy
{
    private const decimal OncePerWeekXpFactor = 0.90m;
    private const decimal UpToThreeDaysXpFactor = 0.80m;
    private const decimal UpToSixDaysXpFactor = 0.70m;
    private const decimal EveryDayXpFactor = 0.60m;

    public bool IsOccurrenceOn(RecurrenceRule rule, DateOnly occurrenceDate)
    {
        RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.Weekly);
        return occurrenceDate >= rule.StartDate
            && (rule.EndDate is null || occurrenceDate <= rule.EndDate.Value)
            && rule.DaysOfWeek.Contains(occurrenceDate.DayOfWeek);
    }

    public IReadOnlyList<DateOnly> GetOccurrences(RecurrenceRule rule, DateOnly from, DateOnly endDate)
    {
        RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.Weekly);
        return RecurrenceStrategyValidation.GetOccurrences(from, endDate, occurrenceDate => IsOccurrenceOn(rule, occurrenceDate));
    }

    public decimal XpFactor(RecurrenceRule rule)
    {
        RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.Weekly);
        return rule.DaysOfWeek.Length switch
        {
            1 => OncePerWeekXpFactor,
            <= 3 => UpToThreeDaysXpFactor,
            <= 6 => UpToSixDaysXpFactor,
            7 => EveryDayXpFactor,
            _ => throw new ArgumentException("Weekly recurrence must contain at most seven days.", nameof(rule))
        };
    }
}
