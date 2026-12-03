using Microsoft.EntityFrameworkCore;
using Questify.Application.Abstractions;
using Questify.Domain.Entities;
using Questify.Infrastructure.Data;

namespace Questify.Infrastructure.Repositories;

public sealed class CompletionRepository(QuestifyDbContext dbContext) : ICompletionRepository
{
    public Task AddAsync(ActivityCompletion completion, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(completion);
        return dbContext.ActivityCompletions.AddAsync(completion, cancellationToken).AsTask();
    }

    Task<ActivityCompletion?> ICompletionRepository.GetByOccurrenceAsync(
        Guid activityId,
        Guid userId,
        DateOnly occurrenceDate,
        CancellationToken cancellationToken) =>
        dbContext.ActivityCompletions.SingleOrDefaultAsync(
            completion => completion.ActivityId == activityId
                && completion.UserId == userId
                && completion.OccurrenceDate == occurrenceDate,
            cancellationToken);

    Task<bool> ICompletionRepository.ExistsAsync(
        Guid activityId,
        Guid userId,
        DateOnly occurrenceDate,
        CancellationToken cancellationToken) =>
        dbContext.ActivityCompletions.AnyAsync(
            completion => completion.ActivityId == activityId
                && completion.UserId == userId
                && completion.OccurrenceDate == occurrenceDate,
            cancellationToken);

    async Task<IReadOnlySet<DateOnly>> ICompletionRepository.ListCompletedOccurrenceDatesAsync(
        Guid activityId,
        Guid userId,
        DateOnly from,
        DateOnly toDate,
        CancellationToken cancellationToken)
    {
        return (await dbContext.ActivityCompletions
                .AsNoTracking()
                .Where(completion => completion.ActivityId == activityId
                    && completion.UserId == userId
                    && completion.OccurrenceDate >= from
                    && completion.OccurrenceDate <= toDate)
                .Select(completion => completion.OccurrenceDate)
                .ToListAsync(cancellationToken))
            .ToHashSet();
    }

    public async Task<int> SumXpAwardedOnLocalDateAsync(
        Guid userId,
        DateOnly localDate,
        CancellationToken cancellationToken)
    {
        return await dbContext.ActivityCompletions
            .Where(completion => completion.UserId == userId
                && completion.CompletedOnLocalDate == localDate)
            .SumAsync(completion => (int?)completion.XpAwarded, cancellationToken)
            ?? 0;
    }

    public Task<int> CountAsync(
        CompletionHistoryFilter filter,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        return ApplyFilter(filter).CountAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ActivityCompletion>> ListAsync(
        CompletionHistoryFilter filter,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var page = NormalizePage(filter.Page);
        return await ApplyFilter(filter)
            .OrderByDescending(completion => completion.CompletedAt)
            .Skip(page.Skip)
            .Take(page.Take)
            .ToListAsync(cancellationToken);
    }

    private IQueryable<ActivityCompletion> ApplyFilter(CompletionHistoryFilter filter)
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

    private static (int Skip, int Take) NormalizePage(PageRequest page)
    {
        var pageNumber = Math.Max(1, page.Page);
        var pageSize = Math.Clamp(page.PageSize, 1, 100);
        return ((pageNumber - 1) * pageSize, pageSize);
    }
}
