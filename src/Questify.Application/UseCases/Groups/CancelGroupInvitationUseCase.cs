using System.Diagnostics.CodeAnalysis;
using Questify.Application.Abstractions;
using Questify.Application.Exceptions;

namespace Questify.Application.UseCases.Groups;

public sealed class CancelGroupInvitationUseCase(
    GroupAccessService accessService,
    IGroupInvitationRepository invitationRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    GroupInvitationMutationServices services)
{
    public async Task ExecuteAsync(
        Guid groupId,
        Guid invitationId,
        CancellationToken cancellationToken)
    {
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            await services.MemberRepository.LockGroupAsync(groupId, token);
            await accessService.RequireLeaderAsync(groupId, token);
            if (await services.GroupRepository.FindActiveByIdAsync(groupId, token) is null)
            {
                throw new NotFoundException("not_found", "Recurso não encontrado");
            }

            var invitation = await invitationRepository.FindForGroupForUpdateAsync(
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
