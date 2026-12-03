using System.Diagnostics.CodeAnalysis;
using Questify.Application.Abstractions;
using Questify.Application.Exceptions;
using Questify.Domain.Exceptions;

namespace Questify.Application.UseCases.Groups;

[SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
    Justification = "Use case dependencies are explicit by design.")]
public sealed class DeclineGroupInvitationUseCase(
    GroupAccessService accessService,
    IGroupInvitationRepository invitationRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task ExecuteAsync(
        Guid invitationId,
        CancellationToken cancellationToken)
    {
        var userId = accessService.RequireAuthenticatedUser();
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var invitation = await invitationRepository.FindPendingForUpdateAsync(
                invitationId,
                userId,
                token);

            if (invitation is null)
            {
                throw new NotFoundException("not_found", "Recurso não encontrado");
            }

            try
            {
                invitation.Decline(timeProvider.GetUtcNow());
            }
            catch (DomainException exception)
            {
                throw new ConflictException(exception.Code, exception.Message);
            }
        }, cancellationToken);
    }
}
