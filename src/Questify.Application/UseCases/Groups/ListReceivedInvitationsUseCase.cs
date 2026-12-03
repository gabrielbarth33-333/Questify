using Questify.Application.Abstractions;
using Questify.Application.DTOs;

namespace Questify.Application.UseCases.Groups;

public sealed class ListReceivedInvitationsUseCase(
    GroupAccessService accessService,
    IGroupInvitationRepository invitationRepository,
    TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<GroupInvitationResponse>> ExecuteAsync(
        CancellationToken cancellationToken)
    {
        var userId = accessService.RequireAuthenticatedUser();
        return await invitationRepository.ListReceivedAsync(
            userId,
            timeProvider.GetUtcNow().UtcDateTime,
            cancellationToken);
    }
}
