using Questify.Application.Abstractions;
using Questify.Application.Exceptions;
using Questify.Domain.Entities;
using Questify.Domain.ValueObjects;

namespace Questify.Application.UseCases.Groups;

public sealed class GroupAccessService(
    ICurrentUser currentUser,
    IGroupRepository groupRepository,
    IGroupMemberRepository memberRepository)
{
    public Guid RequireAuthenticatedUser()
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId == Guid.Empty)
        {
            throw new UnauthorizedException("unauthorized", "Autenticação obrigatória.");
        }

        return currentUser.UserId;
    }

    public async Task<Group> RequireVisibleGroupAsync(
        Guid groupId,
        CancellationToken cancellationToken)
    {
        var userId = RequireAuthenticatedUser();
        var group = await groupRepository.FindVisibleToUserAsync(
            groupId,
            userId,
            cancellationToken);

        if (group is null || group.ArchivedAt.HasValue)
        {
            throw new NotFoundException("not_found", "Recurso não encontrado");
        }

        return group;
    }

    public async Task<GroupMember> RequireMemberAsync(
        Guid groupId,
        CancellationToken cancellationToken)
    {
        await RequireVisibleGroupAsync(groupId, cancellationToken);

        var member = await memberRepository.FindMemberAsync(
            groupId,
            currentUser.UserId,
            cancellationToken);

        if (member is null || member.RemovedAt.HasValue)
        {
            throw new ForbiddenException("forbidden", "Permissão insuficiente.");
        }

        return member;
    }

    public async Task<GroupMember> RequireLeaderAsync(
        Guid groupId,
        CancellationToken cancellationToken)
    {
        var member = await RequireMemberAsync(groupId, cancellationToken);
        if (member.Role != GroupRole.Leader)
        {
            throw new ForbiddenException("forbidden", "Permissão insuficiente.");
        }

        return member;
    }
}
