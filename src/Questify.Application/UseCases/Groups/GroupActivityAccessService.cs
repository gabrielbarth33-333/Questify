using Questify.Application.Abstractions;
using Questify.Application.Exceptions;
using Questify.Domain.Entities;
using Questify.Domain.ValueObjects;

namespace Questify.Application.UseCases.Groups;

public sealed class GroupActivityAccessService(
    IGroupRepository groupRepository,
    IGroupMemberRepository memberRepository)
{
    public async Task<GroupActivityAccess> ResolveAsync(
        Guid groupId,
        Guid userId,
        bool requireLeader)
    {
        return await ResolveAsync(
            new GroupActivityAccessRequest(groupId, userId, requireLeader, CancellationToken.None));
    }

    private async Task<GroupActivityAccess> ResolveAsync(GroupActivityAccessRequest request)
    {
        var groupId = request.GroupId;
        var userId = request.UserId;
        var group = await groupRepository.FindActiveByIdAsync(groupId, request.CancellationToken);
        if (group is null || group.ArchivedAt.HasValue)
        {
            throw new NotFoundException("not_found", "Recurso não encontrado");
        }

        var member = await memberRepository.FindMemberAsync(
            groupId,
            userId,
            request.CancellationToken);
        if (member is null)
        {
            throw new NotFoundException("not_found", "Recurso não encontrado");
        }

        var isLeader = member.Role == GroupRole.Leader;
        if (request.RequireLeader && !isLeader)
        {
            throw new ForbiddenException("forbidden", "Permissão insuficiente.");
        }

        return new GroupActivityAccess(group, member, true, isLeader, true, isLeader);
    }
}

internal sealed record GroupActivityAccessRequest(
    Guid GroupId,
    Guid UserId,
    bool RequireLeader,
    CancellationToken CancellationToken);

public sealed record GroupActivityAccess(
    Group Group,
    GroupMember Member,
    bool IsMember,
    bool IsLeader,
    bool CanView,
    bool CanManage = false);
