using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Questify.Application.Abstractions;
using Questify.Domain.Entities;
using Questify.Domain.ValueObjects;
using Questify.Infrastructure.Data;

namespace Questify.Infrastructure.Repositories;

public sealed class ActivityRepository(QuestifyDbContext dbContext) : IActivityRepository
{
    public Task<int> CountActiveByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken) =>
        dbContext.Activities
            .CountAsync(
                activity => activity.OwnerUserId == ownerUserId && activity.Status == ActivityStatus.Active,
                cancellationToken);

    public Task<int> CountActiveByGroupAsync(Guid groupId, CancellationToken cancellationToken) =>
        dbContext.Activities.CountAsync(
                activity => activity.GroupId == groupId && activity.Status == ActivityStatus.Active,
                cancellationToken);

    public async Task AddAsync(
        Activity activity,
        ActivityEvaluation evaluation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(activity);
        ArgumentNullException.ThrowIfNull(evaluation);

        await dbContext.Activities.AddAsync(activity, cancellationToken);
        await dbContext.ActivityEvaluations.AddAsync(evaluation, cancellationToken);
        dbContext.Entry(evaluation).Property<Guid>("ActivityId").CurrentValue = activity.Id;
    }

    public Task<Activity?> FindOwnedByIdAsync(
        Guid ownerUserId,
        Guid activityId,
        CancellationToken cancellationToken) =>
        dbContext.Activities
            .SingleOrDefaultAsync(
                activity => activity.OwnerUserId == ownerUserId && activity.Id == activityId,
                cancellationToken);

    public Task<Activity?> FindCompletableByIdAsync(
        Guid userId,
        Guid activityId,
        CancellationToken cancellationToken) =>
        dbContext.Activities
            .SingleOrDefaultAsync(
                activity => activity.Id == activityId
                    && ((activity.GroupId == null && activity.OwnerUserId == userId)
                        || (activity.GroupId.HasValue
                            && dbContext.Groups.Any(group =>
                                group.Id == activity.GroupId.Value
                                && group.ArchivedAt == null)
                            && dbContext.GroupMembers.Any(member =>
                                member.GroupId == activity.GroupId.Value
                                && member.UserId == userId))),
                cancellationToken);

    public Task<Activity?> FindOwnedByIdForUpdateAsync(
        Guid ownerUserId,
        Guid activityId,
        CancellationToken cancellationToken) =>
        dbContext.Activities
            .FromSqlInterpolated(
                $"SELECT activity.*, activity.xmin AS \"xmin\" FROM \"activities\" AS activity WHERE activity.\"owner_user_id\" = {ownerUserId} AND activity.\"id\" = {activityId} FOR UPDATE")
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

    public Task<Activity?> FindCompletableByIdForUpdateAsync(
        Guid userId,
        Guid activityId,
        CancellationToken cancellationToken) =>
        dbContext.Activities
            .FromSqlInterpolated(
                $"SELECT activity.*, activity.xmin AS \"xmin\" FROM \"activities\" AS activity WHERE activity.\"id\" = {activityId} AND ((activity.\"group_id\" IS NULL AND activity.\"owner_user_id\" = {userId}) OR (activity.\"group_id\" IS NOT NULL AND EXISTS (SELECT 1 FROM \"groups\" AS group_entity WHERE group_entity.\"id\" = activity.\"group_id\" AND group_entity.\"archived_at\" IS NULL) AND EXISTS (SELECT 1 FROM \"group_members\" AS member WHERE member.\"group_id\" = activity.\"group_id\" AND member.\"user_id\" = {userId}))) FOR UPDATE")
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

    public Task<Activity?> FindOwnedActiveByIdAsync(
        Guid ownerUserId,
        Guid activityId,
        CancellationToken cancellationToken) =>
        dbContext.Activities
            .SingleOrDefaultAsync(
                activity => activity.OwnerUserId == ownerUserId
                    && activity.Id == activityId
                    && activity.Status == ActivityStatus.Active,
                cancellationToken);

    public async Task<IReadOnlyList<Activity>> ListVisibleGroupActivitiesAsync(
        Guid groupId,
        Guid userId,
        CancellationToken cancellationToken) =>
        await dbContext.Activities
            .AsNoTracking()
            .Where(activity =>
                activity.GroupId == groupId
                && activity.Status == ActivityStatus.Active
                && dbContext.Groups.Any(group =>
                    group.Id == groupId && group.ArchivedAt == null)
                && dbContext.GroupMembers.Any(member =>
                    member.GroupId == groupId && member.UserId == userId))
            .OrderByDescending(activity => activity.CreatedAt)
            .ToListAsync(cancellationToken);

    Task<Activity?> IActivityRepository.FindGroupActivityForMemberAsync(
        Guid groupId,
        Guid activityId,
        Guid userId,
        CancellationToken cancellationToken) =>
        dbContext.Activities
            .AsNoTracking()
            .SingleOrDefaultAsync(
                activity => activity.GroupId == groupId
                    && activity.Id == activityId
                    && dbContext.Groups.Any(group =>
                        group.Id == groupId && group.ArchivedAt == null)
                    && dbContext.GroupMembers.Any(member =>
                        member.GroupId == groupId && member.UserId == userId),
                cancellationToken);

    Task<Activity?> IActivityRepository.FindGroupActivityForLeaderAsync(
        Guid groupId,
        Guid activityId,
        Guid leaderUserId,
        CancellationToken cancellationToken) =>
        dbContext.Activities
            .AsNoTracking()
            .SingleOrDefaultAsync(
                activity => activity.GroupId == groupId
                    && activity.Id == activityId
                    && dbContext.Groups.Any(group =>
                        group.Id == groupId && group.ArchivedAt == null)
                    && dbContext.GroupMembers.Any(member =>
                        member.GroupId == groupId
                        && member.UserId == leaderUserId
                        && member.Role == GroupRole.Leader),
                cancellationToken);

    Task<Activity?> IActivityRepository.FindGroupActivityForLeaderForUpdateAsync(
        Guid groupId,
        Guid activityId,
        Guid leaderUserId,
        CancellationToken cancellationToken) =>
        dbContext.Activities.SingleOrDefaultAsync(
            activity => activity.GroupId == groupId
                && activity.Id == activityId
                && dbContext.Groups.Any(group => group.Id == groupId && group.ArchivedAt == null)
                && dbContext.GroupMembers.Any(member =>
                    member.GroupId == groupId
                    && member.UserId == leaderUserId
                    && member.Role == GroupRole.Leader),
            cancellationToken);

    public async Task LockGroupAsync(Guid groupId, CancellationToken cancellationToken)
    {
        if (dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Group locks must be acquired inside a transaction.");
        }

        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({groupId.ToString()}, 0))",
            cancellationToken);
    }

    [SuppressMessage(
        "Major Code Smell",
        "S107:Methods should not have too many parameters",
        Justification = "The repository contract is defined by the approved activity query API.")]
    public async Task<IReadOnlyList<Activity>> ListOwnedAsync(
        Guid ownerUserId,
        ActivityStatus? status,
        ActivityCategory? category,
        CancellationToken cancellationToken)
    {
        var query = dbContext.Activities
            .AsNoTracking()
            .Where(activity => activity.OwnerUserId == ownerUserId);

        if (status.HasValue)
        {
            query = query.Where(activity => activity.Status == status.Value);
        }

        if (category.HasValue)
        {
            query = query.Where(activity => activity.Category == category.Value);
        }

        return await query
            .OrderByDescending(activity => activity.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ActivityEvaluation>> ListEvaluationsAsync(
        Guid ownerUserId,
        Guid activityId,
        CancellationToken cancellationToken)
    {
        return await EvaluationQuery(ownerUserId, activityId)
            .OrderByDescending(evaluation => evaluation.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public Task<ActivityEvaluation?> FindLatestEvaluationAsync(
        Guid ownerUserId,
        Guid activityId,
        CancellationToken cancellationToken) =>
        EvaluationQuery(ownerUserId, activityId)
            .OrderByDescending(evaluation => evaluation.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task AddEvaluationAsync(
        Guid activityId,
        ActivityEvaluation evaluation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(evaluation);
        await dbContext.ActivityEvaluations.AddAsync(evaluation, cancellationToken);
        dbContext.Entry(evaluation).Property<Guid>("ActivityId").CurrentValue = activityId;
    }

    public Task<ActivityEvaluation?> FindLatestEvaluationForActivityAsync(
        Guid activityId,
        CancellationToken cancellationToken) =>
        dbContext.ActivityEvaluations
            .AsNoTracking()
            .Where(evaluation => EF.Property<Guid>(evaluation, "ActivityId") == activityId)
            .OrderByDescending(evaluation => evaluation.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    private IQueryable<ActivityEvaluation> EvaluationQuery(Guid ownerUserId, Guid activityId) =>
        from evaluation in dbContext.ActivityEvaluations.AsNoTracking()
        join activity in dbContext.Activities.AsNoTracking()
            on EF.Property<Guid>(evaluation, "ActivityId") equals activity.Id
        where activity.OwnerUserId == ownerUserId && activity.Id == activityId
        select evaluation;
}
