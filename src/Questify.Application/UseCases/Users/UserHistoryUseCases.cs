using Questify.Application.Abstractions;
using Questify.Application.DTOs;

namespace Questify.Application.UseCases.Users;

public sealed class UserHistoryUseCases(
    GetCompletionHistoryUseCase completionHistory,
    GetXpTransactionHistoryUseCase xpTransactionHistory,
    GetAgendaUseCase agenda)
{
    public Task<PagedResult<CompletionHistoryItem>> GetCompletionHistoryAsync(
        CompletionHistoryFilter filter,
        CancellationToken cancellationToken) =>
        completionHistory.ExecuteAsync(filter, cancellationToken);

    public Task<PagedResult<XpTransactionHistoryItem>> GetXpTransactionHistoryAsync(
        XpTransactionHistoryFilter filter,
        CancellationToken cancellationToken) =>
        xpTransactionHistory.ExecuteAsync(filter, cancellationToken);

    public Task<IReadOnlyList<AgendaItem>> GetAgendaAsync(
        AgendaQuery query,
        CancellationToken cancellationToken) =>
        agenda.ExecuteAsync(query, cancellationToken);
}
