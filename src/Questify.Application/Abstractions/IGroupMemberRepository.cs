using Questify.Application.DTOs;
using Questify.Domain.Entities;

namespace Questify.Application.Abstractions;

public interface IGroupMemberRepository
{
    Task<IReadOnlyList<GroupMemberResponse>> ListMembersAsync(
        Guid groupId,
        CancellationToken cancellationToken);

    Task<GroupMember?> FindMemberAsync(
        Guid groupId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<int> CountMembersAsync(Guid groupId, CancellationToken cancellationToken);

    Task LockGroupAsync(Guid groupId, CancellationToken cancellationToken);

    Task AddAsync(GroupMember member, CancellationToken cancellationToken);

    Task RemoveAsync(GroupMember member, CancellationToken cancellationToken);
}
