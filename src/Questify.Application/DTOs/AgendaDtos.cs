using System.Diagnostics.CodeAnalysis;
using Questify.Domain.ValueObjects;

namespace Questify.Application.DTOs;

public enum AgendaStatus
{
    Pending,
    Completed,
    Upcoming,
    Missed
}

public sealed record AgendaItem(
    Guid ActivityId,
    string Title,
    DateOnly OccurrenceDate,
    AgendaStatus Status,
    int XpReward,
    ActivityCategory Category,
    string Scope = "Personal",
    Guid? GroupId = null);

public sealed record AgendaQuery(DateOnly? From, DateOnly? To);

public sealed record AgendaStatusResolver
{
    public static AgendaStatus Resolve(
        int dayOffset,
        bool completed,
        RecurrenceType recurrenceType,
        bool isUniqueAvailableToday)
    {
        if (completed)
        {
            return AgendaStatus.Completed;
        }

        if (dayOffset < 0)
        {
            return AgendaStatus.Missed;
        }

        if (dayOffset == 0)
        {
            return AgendaStatus.Pending;
        }

        return AgendaStatus.Upcoming;
    }
}
