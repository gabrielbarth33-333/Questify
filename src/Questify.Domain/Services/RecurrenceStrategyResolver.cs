using Questify.Domain.Interfaces;
using Questify.Domain.ValueObjects;

namespace Questify.Domain.Services;

public static class RecurrenceStrategyResolver
{
    public static IRecurrenceStrategy Resolve(RecurrenceType type) =>
        type switch
        {
            RecurrenceType.None => new NoneRecurrenceStrategy(),
            RecurrenceType.Daily => new DailyRecurrenceStrategy(),
            RecurrenceType.Weekly => new WeeklyRecurrenceStrategy(),
            RecurrenceType.Monthly => new MonthlyRecurrenceStrategy(),
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };
}
