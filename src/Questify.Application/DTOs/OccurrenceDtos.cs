namespace Questify.Application.DTOs;

public sealed record GetActivityOccurrencesQuery(
    Guid ActivityId,
    DateOnly From,
    DateOnly To);

public sealed record OccurrenceItem(DateOnly Date, bool IsCompleted);
