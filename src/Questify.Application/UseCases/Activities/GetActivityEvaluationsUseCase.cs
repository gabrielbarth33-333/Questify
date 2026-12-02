using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;

namespace Questify.Application.UseCases.Activities;

public sealed class GetActivityEvaluationsUseCase(ICurrentUser currentUser, IActivityRepository repository)
{
    public async Task<IReadOnlyList<ActivityEvaluationResponse>> ExecuteAsync(
        Guid activityId,
        CancellationToken cancellationToken)
    {
        ActivityUseCaseSupport.EnsureAuthenticated(currentUser);
        var activity = await repository.FindOwnedByIdAsync(currentUser.UserId, activityId, cancellationToken)
            ?? throw new NotFoundException("activity_not_found", "Atividade não encontrada.");
        _ = activity;
        var evaluations = await repository.ListEvaluationsAsync(
            currentUser.UserId,
            activityId,
            cancellationToken);
        return evaluations.Select(ActivityUseCaseSupport.Map).ToArray();
    }
}
