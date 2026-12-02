using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;

namespace Questify.Application.UseCases.Activities;

public sealed class GetActivityUseCase(ICurrentUser currentUser, IActivityRepository repository)
{
    public async Task<ActivityResponse> ExecuteAsync(Guid activityId, CancellationToken cancellationToken)
    {
        ActivityUseCaseSupport.EnsureAuthenticated(currentUser);
        var activity = await repository.FindOwnedByIdAsync(currentUser.UserId, activityId, cancellationToken)
            ?? throw new NotFoundException("activity_not_found", "Atividade não encontrada.");
        return ActivityUseCaseSupport.Map(activity);
    }
}
