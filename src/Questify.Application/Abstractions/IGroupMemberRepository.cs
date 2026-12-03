using Questify.Domain.Entities;

namespace Questify.Application.Abstractions;

public interface IGroupMemberRepository
{
    Task<GroupMember?> FindMemberAsync(
        Guid groupId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<int> CountMembersAsync(Guid groupId, CancellationToken cancellationToken);

    Task AddAsync(GroupMember member, CancellationToken cancellationToken);

    Task RemoveAsync(GroupMember member, CancellationToken cancellationToken);
}
