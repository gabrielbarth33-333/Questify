using Questify.API.Contracts.Activities;
using Questify.Domain.ValueObjects;

namespace Questify.API.Contracts.Groups;

public sealed record GroupActivityRequest(
    string Title,
    string? Description,
    ActivityCategory Category,
    int Weight,
    int Difficulty,
    int? EstimatedDurationMinutes,
    ActivityRecurrenceRequest? Recurrence);

public sealed record GroupCompletionResponse(
    Guid CompletionId,
    Guid UserId,
    string DisplayName,
    DateOnly OccurrenceDate,
    DateTime CompletedAt,
    int XpAwarded);
