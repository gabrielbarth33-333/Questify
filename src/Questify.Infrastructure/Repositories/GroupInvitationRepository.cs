using Microsoft.EntityFrameworkCore;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Domain.Entities;
using Questify.Domain.ValueObjects;
using Questify.Infrastructure.Data;

namespace Questify.Infrastructure.Repositories;

public sealed class GroupInvitationRepository(QuestifyDbContext dbContext) : IGroupInvitationRepository
{
    public Task AddAsync(GroupInvitation invitation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(invitation);
        return dbContext.GroupInvitations.AddAsync(invitation, cancellationToken).AsTask();
    }

    public Task UpdateAsync(GroupInvitation invitation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(invitation);
        dbContext.GroupInvitations.Update(invitation);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<GroupInvitationResponse>> ListSentAsync(
        Guid groupId,
        CancellationToken cancellationToken) =>
        await (from invitation in dbContext.GroupInvitations.AsNoTracking()
               join groupEntity in dbContext.Groups.AsNoTracking() on invitation.GroupId equals groupEntity.Id
               join user in dbContext.Users.AsNoTracking() on invitation.InvitedUserId equals user.Id
               where invitation.GroupId == groupId
               orderby invitation.CreatedAt descending
               select new GroupInvitationResponse(
                   invitation.Id,
                   invitation.GroupId,
                   groupEntity.Name,
                   invitation.InvitedUserId,
                   user.Username,
                   invitation.Status,
                   invitation.CreatedAt,
                   invitation.ExpiresAt,
                   invitation.RespondedAt))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<GroupInvitationResponse>> ListReceivedAsync(
        Guid userId,
        DateTime now,
        CancellationToken cancellationToken) =>
        await (from invitation in dbContext.GroupInvitations.AsNoTracking()
               join groupEntity in dbContext.Groups.AsNoTracking() on invitation.GroupId equals groupEntity.Id
               join user in dbContext.Users.AsNoTracking() on invitation.InvitedUserId equals user.Id
               where invitation.InvitedUserId == userId
                   && invitation.Status == InvitationStatus.Pending
                   && invitation.ExpiresAt > now
                   && groupEntity.ArchivedAt == null
               orderby invitation.CreatedAt descending
               select new GroupInvitationResponse(
                   invitation.Id,
                   invitation.GroupId,
                   groupEntity.Name,
                   invitation.InvitedUserId,
                   user.Username,
                   invitation.Status,
                   invitation.CreatedAt,
                   invitation.ExpiresAt,
                   invitation.RespondedAt))
            .ToListAsync(cancellationToken);

    public Task<GroupInvitation?> FindPendingForUpdateAsync(
        Guid invitationId,
        Guid invitedUserId,
        CancellationToken cancellationToken) =>
        dbContext.GroupInvitations
            .FromSqlInterpolated(
                $"SELECT invitation.* FROM \"group_invitations\" AS invitation WHERE invitation.\"id\" = {invitationId} AND invitation.\"invited_user_id\" = {invitedUserId} AND invitation.\"status\" = {"Pending"} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);

    public Task<Guid?> FindGroupIdAsync(
        Guid invitationId,
        CancellationToken cancellationToken) =>
        dbContext.GroupInvitations
            .AsNoTracking()
            .Where(invitation => invitation.Id == invitationId)
            .Select(invitation => (Guid?)invitation.GroupId)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<GroupInvitation?> FindPendingForGroupForUpdateAsync(
        Guid invitationId,
        Guid groupId,
        CancellationToken cancellationToken) =>
        dbContext.GroupInvitations
            .FromSqlInterpolated(
                $"SELECT invitation.* FROM \"group_invitations\" AS invitation WHERE invitation.\"id\" = {invitationId} AND invitation.\"group_id\" = {groupId} AND invitation.\"status\" = {"Pending"} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);

    public Task<GroupInvitation?> FindPendingForGroupAndUserForUpdateAsync(
        Guid groupId,
        Guid invitedUserId,
        CancellationToken cancellationToken) =>
        dbContext.GroupInvitations
            .FromSqlInterpolated(
                $"SELECT invitation.* FROM \"group_invitations\" AS invitation WHERE invitation.\"group_id\" = {groupId} AND invitation.\"invited_user_id\" = {invitedUserId} AND invitation.\"status\" = {"Pending"} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);

    Task<bool> IGroupInvitationRepository.ExistsPendingAsync(
        Guid groupId,
        Guid invitedUserId,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        ExistsPendingAsync((groupId, invitedUserId, now), cancellationToken);

    private Task<bool> ExistsPendingAsync(
        (Guid GroupId, Guid InvitedUserId, DateTimeOffset Now) query,
        CancellationToken cancellationToken) =>
        dbContext.GroupInvitations
            .AsNoTracking()
            .AnyAsync(
                invitation => invitation.GroupId == query.GroupId
                    && invitation.InvitedUserId == query.InvitedUserId
                    && invitation.Status == InvitationStatus.Pending
                    && invitation.ExpiresAt > query.Now.UtcDateTime,
                cancellationToken);
}
