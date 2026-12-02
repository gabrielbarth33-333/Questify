using Questify.Domain.Entities;
using Questify.Domain.Exceptions;

namespace Questify.Domain.Services;

public static class OccurrenceResolver
{
    private const string OccurrenceUnavailableCode = "occurrence_not_available";
    private const string OccurrenceUnavailableMessage = "A ocorrência não está disponível nesta data.";

    public static DateOnly ResolveForCompletion(Activity activity, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(activity);

        var rule = activity.RecurrenceRule;
        if (today < rule.StartDate)
        {
            throw OccurrenceUnavailable();
        }

        if (rule.Type == ValueObjects.RecurrenceType.None)
        {
            return rule.StartDate;
        }

        return RecurrenceStrategyResolver.Resolve(rule.Type).IsOccurrenceOn(rule, today)
            ? today
            : throw OccurrenceUnavailable();
    }

    public static IReadOnlyList<DateOnly> GetOccurrences(
        Activity activity,
        DateOnly from,
        DateOnly to)
    {
        ArgumentNullException.ThrowIfNull(activity);
        ValidateInterval(from, to);

        return RecurrenceStrategyResolver
            .Resolve(activity.RecurrenceRule.Type)
            .GetOccurrences(activity.RecurrenceRule, from, to);
    }

    private static void ValidateInterval(DateOnly from, DateOnly to)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(from, to, nameof(from));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(to.DayNumber - from.DayNumber, 31, nameof(to));
    }

    private static DomainException OccurrenceUnavailable() =>
        new(OccurrenceUnavailableCode, OccurrenceUnavailableMessage);
}
