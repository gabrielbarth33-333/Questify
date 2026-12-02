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
    public async Task<IReadOnlyList<OccurrenceItem>> ExecuteAsync(
        GetActivityOccurrencesQuery query,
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
        catch (ArgumentOutOfRangeException exception)
        {
            throw new ValidationException(
                "invalid_occurrence_interval",
                exception.Message);
        }

        var result = new List<OccurrenceItem>(dates.Count);
        foreach (var date in dates)
        {
            var completed = await completionRepository.ExistsAsync(
                activity.Id,
                currentUser.UserId,
                date,
                cancellationToken);
            result.Add(new OccurrenceItem(date, completed));
        }

        return result;
    }
}
