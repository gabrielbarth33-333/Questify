using System.Diagnostics.CodeAnalysis;
using Questify.Domain.Entities;
using Questify.Domain.ValueObjects;

namespace Questify.Application.Abstractions;

public interface IActivityRepository
{
    Task<int> CountActiveByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken);

    Task<int> CountActiveByGroupAsync(Guid groupId, CancellationToken cancellationToken);

    Task AddAsync(Activity activity, ActivityEvaluation evaluation, CancellationToken cancellationToken);

    Task<Activity?> FindOwnedByIdAsync(
        Guid ownerUserId,
        Guid activityId,
        CancellationToken cancellationToken);

    async Task<Activity?> FindCompletableByIdAsync(
        Guid userId,
        Guid activityId,
        CancellationToken cancellationToken) =>
        await FindOwnedByIdAsync(userId, activityId, cancellationToken);

    async Task<Activity?> FindOwnedByIdForUpdateAsync(
        Guid ownerUserId,
        Guid activityId,
        CancellationToken cancellationToken) =>
        await FindOwnedByIdAsync(ownerUserId, activityId, cancellationToken);

    async Task<Activity?> FindCompletableByIdForUpdateAsync(
        Guid userId,
        Guid activityId,
        CancellationToken cancellationToken) =>
        await FindCompletableByIdAsync(userId, activityId, cancellationToken);

    async Task<Activity?> FindOwnedActiveByIdAsync(
        Guid ownerUserId,
        Guid activityId,
        CancellationToken cancellationToken)
    {
        var activity = await FindOwnedByIdAsync(ownerUserId, activityId, cancellationToken);
        return activity?.Status == ActivityStatus.Active ? activity : null;
    }

    Task<IReadOnlyList<Activity>> ListVisibleGroupActivitiesAsync(
        Guid groupId,
        Guid userId,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Activity>>([]);

    Task<Activity?> FindGroupActivityForMemberAsync(
        Guid groupId,
        Guid activityId,
        Guid userId,
        CancellationToken cancellationToken) => Task.FromResult<Activity?>(null);

    Task<Activity?> FindGroupActivityForLeaderAsync(
        Guid groupId,
        Guid activityId,
        Guid leaderUserId,
        CancellationToken cancellationToken) => Task.FromResult<Activity?>(null);

    async Task<Activity?> FindGroupActivityForLeaderForUpdateAsync(
        Guid groupId,
        Guid activityId,
        Guid leaderUserId,
        CancellationToken cancellationToken) =>
        await FindGroupActivityForLeaderAsync(groupId, activityId, leaderUserId, cancellationToken);

    Task LockGroupAsync(Guid groupId, CancellationToken cancellationToken) => Task.CompletedTask;

    Task<IReadOnlyList<Activity>> ListOwnedAsync(
        Guid ownerUserId,
        ActivityStatus? status,
        ActivityCategory? category,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ActivityEvaluation>> ListEvaluationsAsync(
        Guid ownerUserId,
        Guid activityId,
        CancellationToken cancellationToken);

    Task<ActivityEvaluation?> FindLatestEvaluationAsync(
        Guid ownerUserId,
        Guid activityId,
        CancellationToken cancellationToken);

    Task<ActivityEvaluation?> FindLatestEvaluationForActivityAsync(
        Guid activityId,
        CancellationToken cancellationToken) =>
        Task.FromResult<ActivityEvaluation?>(null);

    Task AddEvaluationAsync(
        Guid activityId,
        ActivityEvaluation evaluation,
        CancellationToken cancellationToken);
}
