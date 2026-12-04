using Questify.Application.DTOs;

namespace Questify.Application.Abstractions;

public interface IGroupActivityQueries
{
    Task<IReadOnlyList<ActivityResponse>> ListAsync(
        GroupActivityListQuery query,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<GroupActivityCompletionResponse>> ListCompletionsAsync(
        GroupActivityCompletionsQuery query,
        CancellationToken cancellationToken);
}
