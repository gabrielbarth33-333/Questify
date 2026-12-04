using Questify.Application.Abstractions;
using Questify.Application.Exceptions;
using Questify.Domain.ValueObjects;

namespace Questify.Application.UseCases.Groups;

[System.Diagnostics.CodeAnalysis.SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters")]
public sealed class ArchiveGroupActivityUseCase(
    ICurrentUser currentUser,
    IActivityRepository repository,
    IUnitOfWork unitOfWork,
    GroupActivityAccessService accessService,
    TimeProvider timeProvider)
{
    public async Task ExecuteAsync(Guid groupId, Guid activityId, CancellationToken cancellationToken)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId == Guid.Empty)
        {
            throw new UnauthorizedException("unauthorized", "Autenticação obrigatória.");
        }

        await accessService.ResolveAsync(groupId, currentUser.UserId, requireLeader: true);
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            await repository.LockGroupAsync(groupId, token);
            await accessService.ResolveAsync(groupId, currentUser.UserId, requireLeader: true);
            var activity = await repository.FindGroupActivityForLeaderForUpdateAsync(
                groupId, activityId, currentUser.UserId, token)
                ?? throw new NotFoundException("activity_not_found", "Atividade não encontrada.");
            if (activity.Status != ActivityStatus.Archived)
            {
                activity.Archive(timeProvider.GetUtcNow());
            }
        }, cancellationToken);
    }
}
