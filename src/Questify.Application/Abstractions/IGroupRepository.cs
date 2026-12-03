using Questify.Application.DTOs;
using Questify.Domain.Entities;

namespace Questify.Application.Abstractions;

public interface IGroupRepository
{
    Task<int> CountActiveMembershipsAsync(Guid userId, CancellationToken cancellationToken);

    Task AddAsync(Group group, CancellationToken cancellationToken);

    Task UpdateAsync(Group group, CancellationToken cancellationToken);

    Task<Group?> FindActiveByIdAsync(Guid groupId, CancellationToken cancellationToken);

    Task<Group?> FindVisibleToUserAsync(
        Guid groupId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<GroupResponse>> ListVisibleAsync(
        Guid userId,
        CancellationToken cancellationToken);
}
