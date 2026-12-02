namespace Questify.Application.DTOs;

public sealed record CompleteOccurrenceCommand(Guid ActivityId);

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
