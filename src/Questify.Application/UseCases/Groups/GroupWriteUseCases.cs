using System.Diagnostics.CodeAnalysis;
using Questify.Application.DTOs;

namespace Questify.Application.UseCases.Groups;

[SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
    Justification = "The facade groups related write use cases for the HTTP boundary.")]
public sealed class GroupWriteUseCases(
    CreateGroupUseCase createGroup,
    UpdateGroupUseCase updateGroup,
    ArchiveGroupUseCase archiveGroup,
    RemoveGroupMemberUseCase removeMember,
    LeaveGroupUseCase leaveGroup)
{
    public Task<GroupResponse> CreateAsync(
        CreateGroupCommand command, CancellationToken cancellationToken) =>
        createGroup.ExecuteAsync(command, cancellationToken);

    public Task<GroupResponse> UpdateAsync(
        Guid groupId, UpdateGroupCommand command, CancellationToken cancellationToken) =>
        updateGroup.ExecuteAsync(groupId, command, cancellationToken);

    public Task ArchiveAsync(Guid groupId, CancellationToken cancellationToken) =>
        archiveGroup.ExecuteAsync(groupId, cancellationToken);

    public Task RemoveMemberAsync(
        Guid groupId, Guid userId, CancellationToken cancellationToken) =>
        removeMember.ExecuteAsync(groupId, userId, cancellationToken);

    public Task LeaveAsync(Guid groupId, CancellationToken cancellationToken) =>
        leaveGroup.ExecuteAsync(groupId, cancellationToken);
}
