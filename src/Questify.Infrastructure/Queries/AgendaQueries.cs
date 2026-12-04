using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Domain.Interfaces;
using Questify.Domain.Services;
using Questify.Domain.ValueObjects;
using Questify.Infrastructure.Data;

namespace Questify.Infrastructure.Queries;

[SuppressMessage(
    "Major Code Smell",
    "S107:Methods should not have too many parameters",
    Justification = "The query coordinates the current user, local clock, user profile, and database read model.")]
public sealed class AgendaQueries(
    QuestifyDbContext dbContext,
    ICurrentUser currentUser,
    IUserRepository userRepository,
    TimeProvider timeProvider) : IAgendaQueries
{
    public async Task<IReadOnlyList<AgendaItem>> ExecuteAsync(
        AgendaQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var user = await userRepository.FindByIdAsync(currentUser.UserId, cancellationToken);
        if (user is null)
        {
            return [];
        }

        var range = ResolveRange(query, user.TimeZoneId);
        var activities = await LoadActivities(currentUser.UserId, cancellationToken);
        var occurrences = BuildOccurrences(activities, range);
        if (occurrences.Count == 0)
        {
            return [];
        }

        var scope = new CompletionScope(
            currentUser.UserId,
            occurrences.Select(item => item.Activity.Id).Distinct().ToArray(),
            occurrences
                .Where(item => item.IsOverdueUnique)
                .Select(item => item.Activity.Id)
                .Distinct()
                .ToArray(),
            range);
        var completedKeys = await LoadCompletedKeys(scope, cancellationToken);
        var pendingOccurrences = occurrences
            .Where(item => !item.IsOverdueUnique
                || !completedKeys.Contains(item.CompletionKey))
            .ToArray();
        return Project(pendingOccurrences, completedKeys, range.Today);
    }

    private AgendaRange ResolveRange(AgendaQuery query, string timeZoneId)
    {
        var today = LocalDateCalculator.GetDate(timeProvider, timeZoneId);
        return new AgendaRange(query.From ?? today, query.To ?? today.AddDays(6), today);
    }

    private Task<List<Questify.Domain.Entities.Activity>> LoadActivities(
        Guid userId,
        CancellationToken cancellationToken) =>
        dbContext.Activities
            .AsNoTracking()
            .Where(activity => activity.Status == ActivityStatus.Active
                && (activity.OwnerUserId == userId
                    || dbContext.GroupMembers.Any(member =>
                        member.GroupId == activity.GroupId
                        && member.UserId == userId
                        && activity.GroupId != null
                        && dbContext.Groups.Any(group =>
                            group.Id == member.GroupId && group.ArchivedAt == null))))
            .ToListAsync(cancellationToken);

    private static IReadOnlyList<ActivityOccurrence> BuildOccurrences(
        IReadOnlyList<Questify.Domain.Entities.Activity> activities,
        AgendaRange range) =>
        activities
            .SelectMany(activity => BuildActivityOccurrences(activity, range))
            .ToArray();

    private static IReadOnlyList<ActivityOccurrence> BuildActivityOccurrences(
        Questify.Domain.Entities.Activity activity,
        AgendaRange range)
    {
        var isOverdueUnique = activity.RecurrenceRule.Type == RecurrenceType.None
            && activity.RecurrenceRule.StartDate < range.Today
            && range.Today >= range.From
            && range.Today <= range.To;
        if (isOverdueUnique)
        {
            return
            [
                new ActivityOccurrence(
                    activity,
                    range.Today,
                    activity.RecurrenceRule.StartDate,
                    true)
            ];
        }

        return OccurrenceResolver
            .GetOccurrences(activity, range.From, range.To)
            .Select(date => new ActivityOccurrence(activity, date, date, false))
            .ToArray();
    }

    private async Task<IReadOnlySet<CompletionKey>> LoadCompletedKeys(
        CompletionScope scope,
        CancellationToken cancellationToken) =>
        (await dbContext.ActivityCompletions
                .AsNoTracking()
                .Where(completion => completion.UserId == scope.UserId
                    && scope.ActivityIds.Contains(completion.ActivityId)
                    && completion.OccurrenceDate <= scope.Range.To
                    && (completion.OccurrenceDate >= scope.Range.From
                        || scope.OverdueUniqueActivityIds.Contains(completion.ActivityId)))
                .Select(completion => new CompletionKey(
                    completion.ActivityId,
                    completion.OccurrenceDate))
                .ToListAsync(cancellationToken))
            .ToHashSet();

    private static IReadOnlyList<AgendaItem> Project(
        IReadOnlyList<ActivityOccurrence> occurrences,
        IReadOnlySet<CompletionKey> completedKeys,
        DateOnly today) =>
        occurrences
            .Select(occurrence => CreateItem(occurrence, completedKeys, today))
            .OrderBy(item => item.OccurrenceDate)
            .ThenBy(item => item.Status)
            .ThenBy(item => item.Title)
            .ThenBy(item => item.ActivityId)
            .ToArray();

    private static AgendaItem CreateItem(
        ActivityOccurrence occurrence,
        IReadOnlySet<CompletionKey> completedKeys,
        DateOnly today)
    {
        var completed = completedKeys.Contains(
            occurrence.CompletionKey);
        var dayOffset = occurrence.Date.DayNumber - today.DayNumber;
        var isUniqueAvailableToday = occurrence.Activity.RecurrenceRule.Type == RecurrenceType.None
            && occurrence.Date == today;
        return new AgendaItem(
            occurrence.Activity.Id,
            occurrence.Activity.Title,
            occurrence.Date,
            AgendaStatusResolver.Resolve(
                dayOffset,
                completed,
                occurrence.Activity.RecurrenceRule.Type,
                isUniqueAvailableToday),
            occurrence.Activity.XpReward,
            occurrence.Activity.Category,
            occurrence.Activity.GroupId.HasValue ? "Group" : "Personal",
            occurrence.Activity.GroupId);
    }

    private sealed record AgendaRange(DateOnly From, DateOnly To, DateOnly Today);

    private sealed record CompletionScope(
        Guid UserId,
        IReadOnlyCollection<Guid> ActivityIds,
        IReadOnlyCollection<Guid> OverdueUniqueActivityIds,
        AgendaRange Range);

    private sealed record ActivityOccurrence(
        Questify.Domain.Entities.Activity Activity,
        DateOnly Date,
        DateOnly CompletionDate,
        bool IsOverdueUnique)
    {
        public CompletionKey CompletionKey => new(Activity.Id, CompletionDate);
    }

    private readonly record struct CompletionKey(Guid ActivityId, DateOnly OccurrenceDate);
}
