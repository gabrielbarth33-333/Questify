using Questify.Domain.Entities;

namespace Questify.Application.Abstractions;

public interface IXpTransactionRepository
{
    Task AddAsync(XpTransaction transaction, CancellationToken cancellationToken);

    Task<int> CountAsync(
        XpTransactionHistoryFilter filter,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<XpTransaction>> ListAsync(
        XpTransactionHistoryFilter filter,
        CancellationToken cancellationToken);
}
