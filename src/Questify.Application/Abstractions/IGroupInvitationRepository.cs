using System.Diagnostics.CodeAnalysis;
using Questify.Application.DTOs;
using Questify.Domain.Entities;

namespace Questify.Application.Abstractions;

[SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
    Justification = "The timestamp is explicit so pending status is evaluated deterministically.")]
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

    Task<Guid?> FindGroupIdAsync(
        Guid invitationId,
        CancellationToken cancellationToken);

    Task<GroupInvitation?> FindPendingForGroupForUpdateAsync(
        Guid invitationId,
        Guid groupId,
        CancellationToken cancellationToken);

    Task<GroupInvitation?> FindPendingForGroupAndUserForUpdateAsync(
        Guid groupId,
        Guid invitedUserId,
        CancellationToken cancellationToken);

    Task UpdateAsync(GroupInvitation invitation, CancellationToken cancellationToken);

    Task<bool> ExistsPendingAsync(
        Guid groupId,
        Guid invitedUserId,
        DateTimeOffset now,
        CancellationToken cancellationToken);
}
