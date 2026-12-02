using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Domain.Services;

namespace Questify.Application.UseCases.Activities;

public sealed class GetActivityOccurrencesUseCase(
    ICurrentUser currentUser,
    IActivityRepository activityRepository,
    ICompletionRepository completionRepository)
{
    public async Task<IReadOnlyList<OccurrenceResponse>> ExecuteAsync(
        GetOccurrencesQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ActivityUseCaseSupport.EnsureAuthenticated(currentUser);
        var activity = await activityRepository.FindOwnedByIdAsync(
                currentUser.UserId,
                query.ActivityId,
                cancellationToken)
            ?? throw new NotFoundException("activity_not_found", "Atividade não encontrada.");

        IReadOnlyList<DateOnly> dates;
        try
        {
            dates = OccurrenceResolver.GetOccurrences(activity, query.From, query.To);
        }
        catch (ArgumentOutOfRangeException)
        {
            var message = query.From > query.To
                ? "A data inicial não pode ser posterior à data final."
                : "O intervalo de ocorrências não pode exceder 31 dias.";
            throw new ValidationException(
                "invalid_occurrence_interval",
                message);
        }

        var completedDates = await completionRepository.ListCompletedOccurrenceDatesAsync(
            activity.Id,
            currentUser.UserId,
            query.From,
            query.To,
            cancellationToken);

        return dates
            .Select(date => new OccurrenceResponse(date, completedDates.Contains(date)))
            .ToArray();
    }
}
