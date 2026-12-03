using Questify.Application.Abstractions;
using Questify.Application.DTOs;

namespace Questify.Application.UseCases.Groups;

public sealed class ListGroupsUseCase(
    GroupAccessService accessService,
    IGroupRepository groupRepository)
{
    public Task<IReadOnlyList<GroupResponse>> ExecuteAsync(CancellationToken cancellationToken)
    {
        var userId = accessService.RequireAuthenticatedUser();
        return groupRepository.ListVisibleAsync(userId, cancellationToken);
    }
}
