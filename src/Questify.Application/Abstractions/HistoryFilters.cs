namespace Questify.Application.Abstractions;

public sealed record PageRequest(int Page = 1, int PageSize = 20);

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CompletionHistoryFilter(
    Guid UserId,
    PageRequest Page,
    DateOnly? From,
    DateOnly? To,
    Guid? ActivityId);

public sealed record XpTransactionHistoryFilter(
    Guid UserId,
    PageRequest Page,
    DateOnly? From,
    DateOnly? To);
