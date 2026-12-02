using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Domain.ValueObjects;

namespace Questify.Application.UseCases.Activities;

public sealed class ListActivitiesUseCase(ICurrentUser currentUser, IActivityRepository repository)
{
    public async Task<IReadOnlyList<ActivityResponse>> ExecuteAsync(
        ActivityStatus? status,
        ActivityCategory? category,
        CancellationToken cancellationToken)
    {
        ActivityUseCaseSupport.EnsureAuthenticated(currentUser);
        var activities = await repository.ListOwnedAsync(
            currentUser.UserId,
            status ?? ActivityStatus.Active,
            category,
            cancellationToken);
        return activities.Select(activity => ActivityUseCaseSupport.Map(activity)).ToArray();
    }
}
