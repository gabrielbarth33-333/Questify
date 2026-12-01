using Questify.Domain.Interfaces;
using Questify.Domain.ValueObjects;

namespace Questify.Domain.Services;

public sealed class NoneRecurrenceStrategy : IRecurrenceStrategy
{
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
        return 1.00m;
    }
}

internal static class RecurrenceStrategyValidation
{
    public static void RequireType(RecurrenceRule rule, RecurrenceType expected)
    {
        ArgumentNullException.ThrowIfNull(rule);
        if (rule.Type != expected)
        {
            throw new ArgumentException("The recurrence rule type does not match this strategy.", nameof(rule));
        }
    }

    public static void ValidateInterval(DateOnly from, DateOnly endDate)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(from, endDate, nameof(from));

        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            endDate.DayNumber - from.DayNumber + 1,
            62,
            nameof(endDate));
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Major Code Smell",
        "S107:Methods should not have too many parameters",
        Justification = "The helper receives the complete recurrence evaluation context.")]
    internal static List<DateOnly> GetOccurrences(
        DateOnly from,
        DateOnly endDate,
        Func<DateOnly, bool> predicate)
    {
        ValidateInterval(from, endDate);
        var occurrences = new List<DateOnly>();
        var days = endDate.DayNumber - from.DayNumber + 1;
        for (var offset = 0; offset < days; offset++)
        {
            var occurrenceDate = from.AddDays(offset);
            if (predicate(occurrenceDate))
            {
                occurrences.Add(occurrenceDate);
            }
        }

        return occurrences;
    }
}
