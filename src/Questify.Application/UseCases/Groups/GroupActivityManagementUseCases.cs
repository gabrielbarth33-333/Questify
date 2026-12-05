using Questify.Application.DTOs;

namespace Questify.Application.UseCases.Groups;

[System.Diagnostics.CodeAnalysis.SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters")]
public sealed class GroupActivityManagementUseCases(
    CreateGroupActivityUseCase create,
    ListGroupActivitiesUseCase list,
    UpdateGroupActivityUseCase update,
    ArchiveGroupActivityUseCase archive)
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

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters")]
    public Task<ActivityResponse> UpdateAsync(
        GroupActivityUpdateRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return update.ExecuteAsync(request, cancellationToken);
    }

    public Task ArchiveAsync(
        Guid groupId,
        Guid activityId,
        CancellationToken cancellationToken) =>
        archive.ExecuteAsync(groupId, activityId, cancellationToken);
}
