using Microsoft.EntityFrameworkCore;
using Questify.Application.Abstractions;
using Questify.Domain.Entities;
using Questify.Infrastructure.Data;

namespace Questify.Infrastructure.Repositories;

public sealed class GroupMemberRepository(QuestifyDbContext dbContext) : IGroupMemberRepository
{
    public Task<GroupMember?> FindMemberAsync(
        Guid groupId,
        Guid userId,
        CancellationToken cancellationToken) =>
        dbContext.GroupMembers
            .AsNoTracking()
            .SingleOrDefaultAsync(
                member => member.GroupId == groupId && member.UserId == userId,
                cancellationToken);

    public Task<int> CountMembersAsync(Guid groupId, CancellationToken cancellationToken) =>
        dbContext.GroupMembers
            .AsNoTracking()
            .CountAsync(member => member.GroupId == groupId && member.RemovedAt == null, cancellationToken);

    public Task AddAsync(GroupMember member, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(member);
        return dbContext.GroupMembers.AddAsync(member, cancellationToken).AsTask();
    }

    public Task RemoveAsync(GroupMember member, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(member);
        dbContext.GroupMembers.Update(member);
        return Task.CompletedTask;
    }
}
