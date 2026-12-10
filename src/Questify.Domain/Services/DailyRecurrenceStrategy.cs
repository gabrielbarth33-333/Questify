using Questify.Domain.Interfaces;
using Questify.Domain.ValueObjects;

namespace Questify.Domain.Services;

public sealed class DailyRecurrenceStrategy : IRecurrenceStrategy
{
    private const decimal XpFactorValue = 0.60m;

    public bool IsOccurrenceOn(RecurrenceRule rule, DateOnly occurrenceDate)
    {
        RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.Daily);
        return occurrenceDate >= rule.StartDate && (rule.EndDate is null || occurrenceDate <= rule.EndDate.Value);
    }

    public IReadOnlyList<DateOnly> GetOccurrences(RecurrenceRule rule, DateOnly from, DateOnly endDate)
    {
        RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.Daily);
        return RecurrenceStrategyValidation.GetOccurrences(from, endDate, occurrenceDate => IsOccurrenceOn(rule, occurrenceDate));
    }

    public decimal XpFactor(RecurrenceRule rule)
    {
        RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.Daily);
        return XpFactorValue;
    }
}
