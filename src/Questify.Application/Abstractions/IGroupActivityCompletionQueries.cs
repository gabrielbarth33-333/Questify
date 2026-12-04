using Questify.Application.DTOs;

namespace Questify.Application.Abstractions;

public interface IGroupActivityCompletionQueries
{
    Task<IReadOnlyList<GroupActivityCompletionResponse>> ListAsync(
        GroupActivityCompletionsQuery query,
        CancellationToken cancellationToken);
}
