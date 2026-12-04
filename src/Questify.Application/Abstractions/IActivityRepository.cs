using System.Diagnostics.CodeAnalysis;
using Questify.Domain.Entities;
using Questify.Domain.ValueObjects;

namespace Questify.Application.Abstractions;

public interface IActivityRepository
{
    Task<int> CountActiveByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken);

    Task<int> CountActiveByGroupAsync(Guid groupId, CancellationToken cancellationToken) =>
        Task.FromResult(0);

    Task AddAsync(Activity activity, ActivityEvaluation evaluation, CancellationToken cancellationToken);

    Task<Activity?> FindOwnedByIdAsync(
        Guid ownerUserId,
        Guid activityId,
        CancellationToken cancellationToken);

    async Task<Activity?> FindOwnedByIdForUpdateAsync(
        Guid ownerUserId,
        Guid activityId,
        CancellationToken cancellationToken) =>
        await FindOwnedByIdAsync(ownerUserId, activityId, cancellationToken);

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

    [SuppressMessage(
        "Major Code Smell",
        "S107:Methods should not have too many parameters",
        Justification = "The group-scoped repository contract is defined by the approved activity query API.")]
    Task<Activity?> FindGroupActivityForMemberAsync(
        Guid groupId,
        Guid activityId,
        Guid userId,
        CancellationToken cancellationToken) => Task.FromResult<Activity?>(null);

    [SuppressMessage(
        "Major Code Smell",
        "S107:Methods should not have too many parameters",
        Justification = "The group-scoped repository contract is defined by the approved activity query API.")]
    Task<Activity?> FindGroupActivityForLeaderAsync(
        Guid groupId,
        Guid activityId,
        Guid leaderUserId,
        CancellationToken cancellationToken) => Task.FromResult<Activity?>(null);

    Task LockGroupAsync(Guid groupId, CancellationToken cancellationToken) => Task.CompletedTask;

    [SuppressMessage(
        "Major Code Smell",
        "S107:Methods should not have too many parameters",
        Justification = "The repository contract is defined by the approved activity query API.")]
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

    Task AddEvaluationAsync(
        Guid activityId,
        ActivityEvaluation evaluation,
        CancellationToken cancellationToken);
}
