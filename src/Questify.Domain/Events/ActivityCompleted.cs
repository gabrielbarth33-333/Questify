namespace Questify.Domain.Events;

public sealed record ActivityCompleted(
    Guid ActivityId,
    Guid UserId,
    Guid CompletionId,
    DateOnly OccurrenceDate,
    int XpAwarded,
    DateOnly CompletedOnLocalDate);
