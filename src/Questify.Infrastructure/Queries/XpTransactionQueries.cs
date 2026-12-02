using Microsoft.EntityFrameworkCore;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Infrastructure.Data;

namespace Questify.Infrastructure.Queries;

public sealed class XpTransactionQueries(QuestifyDbContext dbContext) : IXpTransactionQueries
{
    public async Task<PagedResult<XpTransactionHistoryItem>> ExecuteAsync(
        XpTransactionHistoryFilter filter,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var page = NormalizePage(filter.Page);
        var query = ApplyFilter(filter);
        var totalCount = await query.CountAsync(cancellationToken);
        var items = page.Skip is null
            ? []
            : await query
                .OrderByDescending(transaction => transaction.OccurredAt)
                .ThenByDescending(transaction => transaction.Id)
                .Skip(page.Skip.Value)
                .Take(page.PageSize)
                .Select(transaction => new XpTransactionHistoryItem(
                    transaction.Id,
                    transaction.Type,
                    transaction.Amount,
                    transaction.SourceCompletionId,
                    transaction.OccurredAt))
                .ToListAsync(cancellationToken);

        return new PagedResult<XpTransactionHistoryItem>(
            items,
            page.Page,
            page.PageSize,
            totalCount);
    }

    private IQueryable<Questify.Domain.Entities.XpTransaction> ApplyFilter(
        XpTransactionHistoryFilter filter)
    {
        var query = dbContext.XpTransactions
            .AsNoTracking()
            .Where(transaction => transaction.UserId == filter.UserId);
        if (filter.From is { } from)
        {
            var fromUtc = ToUtcStart(from);
            query = query.Where(transaction =>
                transaction.OccurredAt >= fromUtc);
        }

        if (filter.To is { } to && to != DateOnly.MaxValue)
        {
            var toUtcExclusive = ToUtcStart(to.AddDays(1));
            query = query.Where(transaction =>
                transaction.OccurredAt < toUtcExclusive);
        }

        return query;
    }

    private static (int Page, int PageSize, int? Skip) NormalizePage(PageRequest page)
    {
        var pageSize = Math.Clamp(page.PageSize, 1, 100);
        var skip = ((long)page.Page - 1) * pageSize;
        return (page.Page, pageSize, skip > int.MaxValue ? null : (int)skip);
    }

    private static DateTime ToUtcStart(DateOnly date) =>
        DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
}
