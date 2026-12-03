using Microsoft.EntityFrameworkCore;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Domain.Entities;
using Questify.Domain.ValueObjects;
using Questify.Infrastructure.Data;

namespace Questify.Infrastructure.Repositories;

public sealed class GroupRepository(QuestifyDbContext dbContext) : IGroupRepository
{
    public async Task<int> CountActiveMembershipsAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Active group counts must be read inside a transaction.");
        }

        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({userId.ToString()}, 0))",
            cancellationToken);

        return await (from groupEntity in dbContext.Groups
         join member in dbContext.GroupMembers on groupEntity.Id equals member.GroupId
         where member.UserId == userId
             && groupEntity.ArchivedAt == null
         select groupEntity).CountAsync(cancellationToken);
    }

    public Task AddAsync(Group group, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(group);
        return dbContext.Groups.AddAsync(group, cancellationToken).AsTask();
    }

    public Task UpdateAsync(Group group, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(group);
        dbContext.Groups.Update(group);
        return Task.CompletedTask;
    }

    public Task<Group?> FindActiveByIdAsync(
        Guid groupId,
        CancellationToken cancellationToken) =>
        dbContext.Groups
            .SingleOrDefaultAsync(
                group => group.Id == groupId && group.ArchivedAt == null,
                cancellationToken);

    public Task<Group?> FindVisibleToUserAsync(
        Guid groupId,
        Guid userId,
        CancellationToken cancellationToken) =>
        dbContext.Groups
            .Where(group => group.Id == groupId
                && group.ArchivedAt == null
                && dbContext.GroupMembers.Any(member =>
                    member.GroupId == group.Id
                    && member.UserId == userId))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<GroupResponse>> ListVisibleAsync(
        Guid userId,
        CancellationToken cancellationToken) =>
        await (from groupEntity in dbContext.Groups.AsNoTracking()
               join member in dbContext.GroupMembers.AsNoTracking()
                   on groupEntity.Id equals member.GroupId
               join leader in dbContext.GroupMembers.AsNoTracking()
                   on member.GroupId equals leader.GroupId
               where member.UserId == userId
                   && groupEntity.ArchivedAt == null
                   && leader.Role == GroupRole.Leader
               orderby groupEntity.CreatedAt descending
               select new GroupResponse(
                   groupEntity.Id,
                   groupEntity.Name,
                   groupEntity.Description,
                   groupEntity.TimeZoneId,
                   leader.UserId,
                   groupEntity.CreatedAt,
                   groupEntity.UpdatedAt))
            .ToListAsync(cancellationToken);
}
