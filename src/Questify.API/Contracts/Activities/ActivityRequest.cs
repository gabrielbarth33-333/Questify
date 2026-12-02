using Questify.Domain.ValueObjects;

namespace Questify.API.Contracts.Activities;

public sealed record ActivityRequest(
    string Title,
    string? Description,
    ActivityCategory Category,
    int Weight,
    int Difficulty,
    int? EstimatedDurationMinutes,
    ActivityRecurrenceRequest? Recurrence);

public sealed record ActivityRecurrenceRequest(
    RecurrenceType Type,
    DateOnly StartDate,
    DateOnly? EndDate,
    IReadOnlyCollection<DayOfWeek>? DaysOfWeek,
    int? DayOfMonth);
