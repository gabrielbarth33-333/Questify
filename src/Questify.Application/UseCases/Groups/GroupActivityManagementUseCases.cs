using Questify.Application.DTOs;

namespace Questify.Application.UseCases.Groups;

public sealed class GroupActivityManagementUseCases(
    CreateGroupActivityUseCase create,
    ListGroupActivitiesUseCase list)
{
    public Task<ActivityResponse> CreateAsync(
        Guid groupId,
        CreateActivityCommand command,
        CancellationToken cancellationToken) =>
        create.ExecuteAsync(groupId, command, cancellationToken);

    public Task<IReadOnlyList<ActivityResponse>> ListAsync(
        Guid groupId,
        CancellationToken cancellationToken) =>
        list.ExecuteAsync(groupId, cancellationToken);
}
