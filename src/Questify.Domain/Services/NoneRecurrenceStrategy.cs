using Questify.Domain.Interfaces;
using Questify.Domain.ValueObjects;

namespace Questify.Domain.Services;

public sealed class NoneRecurrenceStrategy : IRecurrenceStrategy
{
    private const decimal XpFactorValue = 1.00m;

    public bool IsOccurrenceOn(RecurrenceRule rule, DateOnly occurrenceDate)
    {
        RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.None);
        return occurrenceDate == rule.StartDate;
    }

    public IReadOnlyList<DateOnly> GetOccurrences(RecurrenceRule rule, DateOnly from, DateOnly endDate)
    {
        RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.None);
        RecurrenceStrategyValidation.ValidateInterval(from, endDate);
        return rule.StartDate >= from && rule.StartDate <= endDate ? [rule.StartDate] : [];
    }

    public decimal XpFactor(RecurrenceRule rule)
    {
        RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.None);
        return XpFactorValue;
    }
}
