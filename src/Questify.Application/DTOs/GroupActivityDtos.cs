namespace Questify.Application.DTOs;

public sealed record GroupActivityListQuery(Guid GroupId, Guid UserId);

public sealed record GroupActivityCompletionsQuery(
    Guid GroupId,
    Guid ActivityId,
    Guid UserId);

public sealed record GroupActivityCompletionResponse(
    Guid CompletionId,
    Guid UserId,
    string DisplayName,
    DateOnly OccurrenceDate,
    DateTime CompletedAt,
    int XpAwarded);
