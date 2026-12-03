using Questify.Domain.Entities;

namespace Questify.Application.Abstractions;

public interface IGroupInvitationRepository
{
    Task<GroupInvitation?> FindPendingForUpdateAsync(
        Guid invitationId,
        Guid invitedUserId,
        CancellationToken cancellationToken);

    Task<bool> ExistsPendingAsync(
        Guid groupId,
        Guid invitedUserId,
        CancellationToken cancellationToken);
}
