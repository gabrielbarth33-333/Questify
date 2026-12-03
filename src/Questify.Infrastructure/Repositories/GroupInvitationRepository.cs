using Microsoft.EntityFrameworkCore;
using Questify.Application.Abstractions;
using Questify.Domain.Entities;
using Questify.Domain.ValueObjects;
using Questify.Infrastructure.Data;

namespace Questify.Infrastructure.Repositories;

public sealed class GroupInvitationRepository(QuestifyDbContext dbContext) : IGroupInvitationRepository
{
    public Task<GroupInvitation?> FindPendingForUpdateAsync(
        Guid invitationId,
        Guid invitedUserId,
        CancellationToken cancellationToken) =>
        dbContext.GroupInvitations
            .FromSqlInterpolated(
                $"SELECT invitation.* FROM \"group_invitations\" AS invitation WHERE invitation.\"id\" = {invitationId} AND invitation.\"invited_user_id\" = {invitedUserId} AND invitation.\"status\" = {"Pending"} FOR UPDATE")
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

    public Task<bool> ExistsPendingAsync(
        Guid groupId,
        Guid invitedUserId,
        CancellationToken cancellationToken) =>
        dbContext.GroupInvitations
            .AsNoTracking()
            .AnyAsync(
                invitation => invitation.GroupId == groupId
                    && invitation.InvitedUserId == invitedUserId
                    && invitation.Status == InvitationStatus.Pending,
                cancellationToken);
}
