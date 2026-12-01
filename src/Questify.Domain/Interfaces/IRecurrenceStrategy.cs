using Questify.Domain.ValueObjects;

namespace Questify.Domain.Interfaces;

public interface IRecurrenceStrategy
{
    bool IsOccurrenceOn(RecurrenceRule rule, DateOnly occurrenceDate);

    IReadOnlyList<DateOnly> GetOccurrences(
        RecurrenceRule rule,
        DateOnly from,
        DateOnly endDate);

    decimal XpFactor(RecurrenceRule rule);
}
