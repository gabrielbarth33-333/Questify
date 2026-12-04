using Questify.Application.Abstractions;
using Questify.Application.DTOs;

namespace Questify.Application.UseCases.Groups;

public sealed class ListGroupActivitiesUseCase(
    ICurrentUser currentUser,
    IActivityRepository repository,
    GroupActivityAccessService accessService)
{
    public async Task<IReadOnlyList<ActivityResponse>> ExecuteAsync(
        Guid groupId,
        CancellationToken cancellationToken)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId == Guid.Empty)
        {
            throw new Questify.Application.Exceptions.UnauthorizedException(
                "unauthorized", "Autenticação obrigatória.");
        }

        await accessService.ResolveAsync(groupId, currentUser.UserId, requireLeader: false);
        var activities = await repository.ListVisibleGroupActivitiesAsync(
            groupId, currentUser.UserId, cancellationToken);
        return activities.Select(activity =>
            Questify.Application.UseCases.Activities.ActivityUseCaseSupport.Map(activity)).ToArray();
    }
}
