using Questify.Domain.ValueObjects;

namespace Questify.Domain.Services;

internal static class RecurrenceStrategyValidation
{
    public static void RequireType(RecurrenceRule rule, RecurrenceType expected)
    {
        ArgumentNullException.ThrowIfNull(rule);
        if (rule.Type != expected)
        {
            throw new ArgumentException(
                "The recurrence rule type does not match this strategy.",
                nameof(rule));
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
