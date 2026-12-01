using Questify.Domain.Interfaces;
using Questify.Domain.ValueObjects;

namespace Questify.Domain.Services;

public sealed class WeeklyRecurrenceStrategy : IRecurrenceStrategy
{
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
            1 => 0.90m,
            <= 3 => 0.80m,
            <= 6 => 0.70m,
            7 => 0.60m,
            _ => throw new ArgumentException("Weekly recurrence must contain at most seven days.", nameof(rule))
        };
    }
}
