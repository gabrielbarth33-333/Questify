using Questify.Application.DTOs;

namespace Questify.Application.UseCases.Groups;

public sealed class GroupInvitationUseCases(
    SendGroupInvitationUseCase sendInvitation,
    CancelGroupInvitationUseCase cancelInvitation)
{
    public Task SendAsync(
        SendGroupInvitationCommand command, CancellationToken cancellationToken) =>
        sendInvitation.ExecuteAsync(command, cancellationToken);

    public Task CancelAsync(
        Guid groupId, Guid invitationId, CancellationToken cancellationToken) =>
        cancelInvitation.ExecuteAsync(groupId, invitationId, cancellationToken);
}
