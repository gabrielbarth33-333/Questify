using Questify.Application.DTOs;

namespace Questify.Application.Abstractions;

public interface ICompletionQueries
{
    Task<PagedResult<CompletionHistoryItem>> ExecuteAsync(
        CompletionHistoryFilter filter,
        CancellationToken cancellationToken);
}
