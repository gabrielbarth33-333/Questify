using Microsoft.EntityFrameworkCore;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Infrastructure.Data;

namespace Questify.Infrastructure.Queries;

public sealed class CompletionQueries(QuestifyDbContext dbContext) : ICompletionQueries
{
    public async Task<PagedResult<CompletionHistoryItem>> ExecuteAsync(
        CompletionHistoryFilter filter,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var page = NormalizePage(filter.Page);
        var query = ApplyFilter(filter);
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(completion => completion.CompletedAt)
            .ThenByDescending(completion => completion.Id)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .Select(completion => new CompletionHistoryItem(
                completion.Id,
                completion.ActivityId,
                completion.OccurrenceDate,
                completion.CompletedAt,
                completion.CompletedOnLocalDate,
                completion.XpAwarded,
                completion.DurationMinutesSnapshot,
                completion.CategorySnapshot))
            .ToListAsync(cancellationToken);

        return new PagedResult<CompletionHistoryItem>(
            items,
            page.Page,
            page.PageSize,
            totalCount);
    }

    private IQueryable<Questify.Domain.Entities.ActivityCompletion> ApplyFilter(
        CompletionHistoryFilter filter)
    {
        var query = dbContext.ActivityCompletions
            .AsNoTracking()
            .Where(completion => completion.UserId == filter.UserId);
        if (filter.From is { } from)
        {
            query = query.Where(completion => completion.CompletedOnLocalDate >= from);
        }

        if (filter.To is { } to)
        {
            query = query.Where(completion => completion.CompletedOnLocalDate <= to);
        }

        if (filter.ActivityId is { } activityId)
        {
            query = query.Where(completion => completion.ActivityId == activityId);
        }

        return query;
    }

    private static (int Page, int PageSize, int Skip) NormalizePage(PageRequest page)
    {
        var pageSize = Math.Clamp(page.PageSize, 1, 100);
        return (page.Page, pageSize, checked((page.Page - 1) * pageSize));
    }
}
