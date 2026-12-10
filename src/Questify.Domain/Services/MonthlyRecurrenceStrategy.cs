using Questify.Domain.Interfaces;
using Questify.Domain.ValueObjects;

namespace Questify.Domain.Services;

public sealed class MonthlyRecurrenceStrategy : IRecurrenceStrategy
{
    private const decimal XpFactorValue = 1.00m;

    public bool IsOccurrenceOn(RecurrenceRule rule, DateOnly occurrenceDate)
    {
        RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.Monthly);
        var lastDay = DateTime.DaysInMonth(occurrenceDate.Year, occurrenceDate.Month);
        var expectedDay = Math.Min(rule.DayOfMonth!.Value, lastDay);
        return occurrenceDate >= rule.StartDate
            && (rule.EndDate is null || occurrenceDate <= rule.EndDate.Value)
            && occurrenceDate.Day == expectedDay;
    }

    public IReadOnlyList<DateOnly> GetOccurrences(RecurrenceRule rule, DateOnly from, DateOnly endDate)
    {
        RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.Monthly);
        return RecurrenceStrategyValidation.GetOccurrences(from, endDate, occurrenceDate => IsOccurrenceOn(rule, occurrenceDate));
    }

    public decimal XpFactor(RecurrenceRule rule)
    {
        RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.Monthly);
        return XpFactorValue;
    }
}
