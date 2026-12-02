namespace Questify.Application.DTOs;

public sealed record GetOccurrencesQuery(
    Guid ActivityId,
    DateOnly From,
    DateOnly To);

public sealed record OccurrenceResponse(DateOnly Date, bool IsCompleted);
