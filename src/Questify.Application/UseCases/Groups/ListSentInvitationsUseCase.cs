using Questify.Application.Abstractions;
using Questify.Application.DTOs;

namespace Questify.Application.UseCases.Groups;

public sealed class ListSentInvitationsUseCase(
    GroupAccessService accessService,
    IGroupInvitationRepository invitationRepository)
{
    public async Task<IReadOnlyList<GroupInvitationResponse>> ExecuteAsync(
        Guid groupId,
        CancellationToken cancellationToken)
    {
        await accessService.RequireLeaderAsync(groupId, cancellationToken);
        return await invitationRepository.ListSentAsync(groupId, cancellationToken);
    }
}
