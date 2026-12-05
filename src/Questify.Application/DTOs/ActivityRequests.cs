using Questify.Domain.ValueObjects;

namespace Questify.Application.DTOs;

public sealed record ActivityRecurrenceInput(
    RecurrenceType Type,
    DateOnly StartDate,
    DateOnly? EndDate,
    IReadOnlyCollection<DayOfWeek>? DaysOfWeek,
    int? DayOfMonth)
{
    public RecurrenceRule ToRule(DateOnly today) =>
        RecurrenceRule.Create(Type, StartDate, EndDate, DaysOfWeek, DayOfMonth, today);
}

public sealed record CreateActivityCommand(
    string Title,
    string? Description,
    ActivityCategory Category,
    int? EstimatedDurationMinutes,
    int Weight,
    int Difficulty,
    ActivityRecurrenceInput Recurrence);

public sealed record UpdateActivityCommand(
    string Title,
    string? Description,
    ActivityCategory Category,
    int? EstimatedDurationMinutes,
    int Weight,
    int Difficulty,
    ActivityRecurrenceInput Recurrence);

public sealed record GroupActivityUpdateRequest(
    Guid GroupId,
    Guid ActivityId,
    UpdateActivityCommand Command);
