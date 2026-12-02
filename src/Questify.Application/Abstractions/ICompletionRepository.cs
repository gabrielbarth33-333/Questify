using System.Diagnostics.CodeAnalysis;
using Questify.Domain.Entities;

namespace Questify.Application.Abstractions;

public interface ICompletionRepository
{
    Task AddAsync(ActivityCompletion completion, CancellationToken cancellationToken);

    [SuppressMessage(
        "Major Code Smell",
        "S107:Methods should not have too many parameters",
        Justification = "The repository contract is defined by the phase-4 persistence API.")]
    Task<ActivityCompletion?> GetByOccurrenceAsync(
        Guid activityId,
        Guid userId,
        DateOnly occurrenceDate,
        CancellationToken cancellationToken);

    [SuppressMessage(
        "Major Code Smell",
        "S107:Methods should not have too many parameters",
        Justification = "The repository contract is defined by the phase-4 persistence API.")]
    Task<bool> ExistsAsync(
        Guid activityId,
        Guid userId,
        DateOnly occurrenceDate,
        CancellationToken cancellationToken);

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Major Code Smell",
        "S107:Methods should not have too many parameters",
        Justification = "The repository query is defined by the occurrence projection contract.")]
    async Task<IReadOnlySet<DateOnly>> ListCompletedOccurrenceDatesAsync(
        Guid activityId,
        Guid userId,
        DateOnly from,
        DateOnly toDate,
        CancellationToken cancellationToken)
    {
        var dates = new HashSet<DateOnly>();
        for (var date = from; date <= toDate; date = date.AddDays(1))
        {
            if (await ExistsAsync(activityId, userId, date, cancellationToken))
            {
                dates.Add(date);
            }
        }

        return dates;
    }

    Task<int> SumXpAwardedOnLocalDateAsync(
        Guid userId,
        DateOnly localDate,
        CancellationToken cancellationToken);

    Task<int> CountAsync(
        CompletionHistoryFilter filter,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ActivityCompletion>> ListAsync(
        CompletionHistoryFilter filter,
        CancellationToken cancellationToken);
}
