using System.Diagnostics.CodeAnalysis;
using Questify.Application.Abstractions;
using Questify.Application.Exceptions;

namespace Questify.Application.UseCases.Activities;

public sealed class ArchiveActivityUseCase(
    ICurrentUser currentUser,
    IActivityRepository repository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task ExecuteAsync(Guid activityId, CancellationToken cancellationToken)
    {
        ActivityUseCaseSupport.EnsureAuthenticated(currentUser);
        var activity = await repository.FindOwnedByIdAsync(currentUser.UserId, activityId, cancellationToken)
            ?? throw new NotFoundException("activity_not_found", "Atividade não encontrada.");
        if (activity.Status == Domain.ValueObjects.ActivityStatus.Archived)
        {
            return;
        }

        await unitOfWork.ExecuteInTransactionAsync(
            _ =>
            {
                activity.Archive(timeProvider.GetUtcNow());
                return Task.CompletedTask;
            },
            cancellationToken);
    }
}
