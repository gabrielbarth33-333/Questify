using System.Diagnostics.CodeAnalysis;
using Questify.Application.DTOs;
using Questify.Domain.ValueObjects;

namespace Questify.Application.UseCases.Activities;

[SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
    Justification = "The facade groups the independent activity management use cases for the HTTP controller.")]
public sealed class ActivityManagementUseCases(
    ListActivitiesUseCase list,
    GetActivityUseCase get,
    UpdateActivityUseCase update,
    ArchiveActivityUseCase archive,
    GetActivityEvaluationsUseCase evaluations)
{
    public Task<IReadOnlyList<ActivityResponse>> ListAsync(
        ActivityStatus? status,
        ActivityCategory? category,
        CancellationToken cancellationToken) =>
        list.ExecuteAsync(status, category, cancellationToken);

    public Task<ActivityResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        get.ExecuteAsync(id, cancellationToken);

    public Task<ActivityResponse> UpdateAsync(
        Guid id,
        UpdateActivityCommand command,
        CancellationToken cancellationToken) =>
        update.ExecuteAsync(id, command, cancellationToken);

    public Task ArchiveAsync(Guid id, CancellationToken cancellationToken) =>
        archive.ExecuteAsync(id, cancellationToken);

    public Task<IReadOnlyList<ActivityEvaluationResponse>> EvaluationsAsync(
        Guid id,
        CancellationToken cancellationToken) =>
        evaluations.ExecuteAsync(id, cancellationToken);
}
