using Questify.Domain.Services;

namespace Questify.Application.UseCases.Activities;

public sealed class CompletionClock(TimeProvider timeProvider)
{
    private readonly TimeProvider _timeProvider =
        timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

    public CompletionTiming GetTiming(string timeZoneId)
    {
        var now = _timeProvider.GetUtcNow();
        return new CompletionTiming(now, LocalDateCalculator.GetDate(now, timeZoneId));
    }
}

public sealed record CompletionTiming(DateTimeOffset Now, DateOnly LocalDate);

public sealed record CompletionContext(
    Guid UserId,
    Questify.Domain.Entities.Activity Activity,
    DateOnly OccurrenceDate,
    CompletionTiming Timing);
