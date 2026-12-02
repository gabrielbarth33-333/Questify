namespace Questify.API.Contracts.Activities;

public sealed record CompletionResponse(
    Guid CompletionId,
    Guid ActivityId,
    DateOnly OccurrenceDate,
    DateTime CompletedAt,
    int XpAwarded,
    bool XpCappedByDailyLimit,
    long TotalXp,
    int Level,
    bool LeveledUp,
    int CurrentStreak);

public sealed record OccurrenceResponse(DateOnly Date, bool IsCompleted);

public sealed class OccurrenceRangeRequest
{
    public string? From { get; init; }

    public string? To { get; init; }
}
