using System.Diagnostics.CodeAnalysis;
using Questify.Application.DTOs;

namespace Questify.Application.UseCases.Groups;

public sealed class GroupReadUseCases(
    ListGroupsUseCase listGroups,
    GetGroupUseCase getGroup,
    ListGroupMembersUseCase listMembers,
    ListSentInvitationsUseCase listSentInvitations)
{
    public Task<IReadOnlyList<GroupResponse>> ListAsync(CancellationToken cancellationToken) =>
        listGroups.ExecuteAsync(cancellationToken);

    public Task<GroupResponse> GetAsync(Guid groupId, CancellationToken cancellationToken) =>
        getGroup.ExecuteAsync(groupId, cancellationToken);

    public Task<IReadOnlyList<GroupMemberResponse>> MembersAsync(
        Guid groupId, CancellationToken cancellationToken) =>
        listMembers.ExecuteAsync(groupId, cancellationToken);

    public Task<IReadOnlyList<GroupInvitationResponse>> InvitationsAsync(
        Guid groupId, CancellationToken cancellationToken) =>
        listSentInvitations.ExecuteAsync(groupId, cancellationToken);
}
