using Questify.Application.DTOs;

namespace Questify.Application.Abstractions;

public interface IXpTransactionQueries
{
    Task<PagedResult<XpTransactionHistoryItem>> ExecuteAsync(
        XpTransactionHistoryFilter filter,
        CancellationToken cancellationToken);
}
