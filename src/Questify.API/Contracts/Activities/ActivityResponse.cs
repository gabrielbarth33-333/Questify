using System.Text.Json.Serialization;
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
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    ActivityEvaluationResponse? Evaluation,
    string Scope = "Personal",
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    Guid? GroupId = null);
