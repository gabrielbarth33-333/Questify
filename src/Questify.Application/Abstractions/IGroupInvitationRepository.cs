using Questify.Application.DTOs;
using Questify.Domain.Entities;

namespace Questify.Application.Abstractions;

public interface IGroupInvitationRepository
{
    Task AddAsync(GroupInvitation invitation, CancellationToken cancellationToken);

    Task<IReadOnlyList<GroupInvitationResponse>> ListSentAsync(
        Guid groupId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<GroupInvitationResponse>> ListReceivedAsync(
        Guid userId,
        DateTime now,
        CancellationToken cancellationToken);

    Task<GroupInvitation?> FindPendingForUpdateAsync(
        Guid invitationId,
        Guid invitedUserId,
        CancellationToken cancellationToken);

    Task<GroupInvitation?> FindPendingForGroupForUpdateAsync(
        Guid invitationId,
        Guid groupId,
        CancellationToken cancellationToken);

    Task<bool> ExistsPendingAsync(
        Guid groupId,
        Guid invitedUserId,
        CancellationToken cancellationToken);
}
