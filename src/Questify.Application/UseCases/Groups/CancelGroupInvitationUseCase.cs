using System.Diagnostics.CodeAnalysis;
using Questify.Application.Abstractions;
using Questify.Application.Exceptions;

namespace Questify.Application.UseCases.Groups;

[SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
    Justification = "Use case dependencies are explicit by design.")]
public sealed class CancelGroupInvitationUseCase(
    GroupAccessService accessService,
    IGroupInvitationRepository invitationRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task ExecuteAsync(
        Guid groupId,
        Guid invitationId,
        CancellationToken cancellationToken)
    {
        await accessService.RequireLeaderAsync(groupId, cancellationToken);
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var invitation = await invitationRepository.FindPendingForGroupForUpdateAsync(
                invitationId,
                groupId,
                token);

            if (invitation is null)
            {
                throw new NotFoundException("not_found", "Recurso não encontrado");
            }

            invitation.Cancel(timeProvider.GetUtcNow());
        }, cancellationToken);
    }
}
