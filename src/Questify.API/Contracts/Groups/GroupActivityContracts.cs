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
