using Microsoft.EntityFrameworkCore;
using Questify.Application.Abstractions;
using Questify.Domain.Entities;
using Questify.Infrastructure.Data;

namespace Questify.Infrastructure.Repositories;

public sealed class XpTransactionRepository(QuestifyDbContext dbContext) : IXpTransactionRepository
{
    public Task AddAsync(XpTransaction transaction, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        return dbContext.XpTransactions.AddAsync(transaction, cancellationToken).AsTask();
    }

    public Task<int> CountAsync(
        XpTransactionHistoryFilter filter,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        return ApplyFilter(filter).CountAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<XpTransaction>> ListAsync(
        XpTransactionHistoryFilter filter,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var page = NormalizePage(filter.Page);
        return await ApplyFilter(filter)
            .OrderByDescending(transaction => transaction.OccurredAt)
            .Skip(page.Skip)
            .Take(page.Take)
            .ToListAsync(cancellationToken);
    }

    private IQueryable<XpTransaction> ApplyFilter(XpTransactionHistoryFilter filter)
    {
        var query = dbContext.XpTransactions
            .AsNoTracking()
            .Where(transaction => transaction.UserId == filter.UserId);
        if (filter.From is { } from)
        {
            query = query.Where(transaction => transaction.OccurredAt >= from.ToDateTime(TimeOnly.MinValue));
        }

        if (filter.To is { } to)
        {
            query = query.Where(transaction => transaction.OccurredAt < to.AddDays(1).ToDateTime(TimeOnly.MinValue));
        }

        return query;
    }

    private static (int Skip, int Take) NormalizePage(PageRequest page)
    {
        var pageNumber = Math.Max(1, page.Page);
        var pageSize = Math.Clamp(page.PageSize, 1, 100);
        return ((pageNumber - 1) * pageSize, pageSize);
    }
}
