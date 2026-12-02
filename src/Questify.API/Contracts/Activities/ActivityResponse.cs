using Questify.Domain.ValueObjects;

namespace Questify.API.Contracts.Activities;

public sealed record ActivityResponse(
    Guid Id,
    string Title,
    string? Description,
    ActivityCategory Category,
    int Weight,
    int Difficulty,
    int? EstimatedDurationMinutes,
    int XpReward,
    ActivityRecurrenceRequest Recurrence,
    ActivityStatus Status,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    ActivityEvaluationResponse? Evaluation);
