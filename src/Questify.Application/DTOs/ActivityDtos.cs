using Questify.Domain.ValueObjects;

namespace Questify.Application.DTOs;

public sealed record ActivityResponse(
    Guid Id,
    string Title,
    string? Description,
    ActivityCategory Category,
    int Weight,
    int Difficulty,
    int? EstimatedDurationMinutes,
    int XpReward,
    ActivityRecurrenceInput Recurrence,
    ActivityStatus Status,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    ActivityEvaluationResponse? Evaluation)
{
    public string Scope { get; init; } = "Personal";

    public Guid? GroupId { get; init; }
}

public sealed record ActivityEvaluationResponse(
    int RequestedWeight,
    int RequestedDifficulty,
    int AcceptedWeight,
    int AcceptedDifficulty,
    bool WasAdjusted,
    string Justification,
    decimal? Confidence,
    string Provider,
    string ModelId,
    string CriteriaVersion,
    string InputHash,
    int XpRewardCalculated);
