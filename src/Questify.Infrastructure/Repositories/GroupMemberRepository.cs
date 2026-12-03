using Microsoft.EntityFrameworkCore;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Domain.Entities;
using Questify.Infrastructure.Data;

namespace Questify.Infrastructure.Repositories;

public sealed class GroupMemberRepository(QuestifyDbContext dbContext) : IGroupMemberRepository
{
    public async Task<IReadOnlyList<GroupMemberResponse>> ListMembersAsync(
        Guid groupId,
        CancellationToken cancellationToken) =>
        await (from member in dbContext.GroupMembers.AsNoTracking()
               join user in dbContext.Users.AsNoTracking() on member.UserId equals user.Id
               where member.GroupId == groupId
               orderby member.JoinedAt
               select new GroupMemberResponse(
                   user.Id,
                   user.Username,
                   user.DisplayName,
                   member.Role,
                   member.JoinedAt))
            .ToListAsync(cancellationToken);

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
            .CountAsync(member => member.GroupId == groupId, cancellationToken);

    public async Task LockGroupAsync(Guid groupId, CancellationToken cancellationToken)
    {
        if (dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Group locks must be acquired inside a transaction.");
        }

        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({groupId.ToString()}, 0))",
            cancellationToken);
    }

    public Task AddAsync(GroupMember member, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(member);
        return dbContext.GroupMembers.AddAsync(member, cancellationToken).AsTask();
    }

    public Task RemoveAsync(GroupMember member, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(member);
        dbContext.GroupMembers.Remove(member);
        return Task.CompletedTask;
    }
}
