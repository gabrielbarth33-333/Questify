using Questify.Domain.ValueObjects;

namespace Questify.Application.DTOs;

public sealed record ActivityEvaluationRequest(
    string Title,
    string? Description,
    ActivityCategory Category,
    int? EstimatedDurationMinutes,
    int RequestedWeight,
    int RequestedDifficulty);

public sealed record ActivityEvaluationResult(
    int RecommendedWeight,
    int RecommendedDifficulty,
    string Justification,
    decimal? Confidence,
    string Provider,
    string ModelId,
    string CriteriaVersion);
