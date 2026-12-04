using Microsoft.EntityFrameworkCore;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Infrastructure.Data;

namespace Questify.Infrastructure.Queries;

public sealed class GroupActivityCompletionQueries(
    QuestifyDbContext dbContext,
    IGroupRepository groupRepository) : IGroupActivityCompletionQueries
{
    public async Task<IReadOnlyList<GroupActivityCompletionResponse>> ListAsync(
        GroupActivityCompletionsQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await EnsureAuthorizedAsync(query, cancellationToken);
        return await QueryCompletionsAsync(query, cancellationToken);
    }

    private async Task EnsureAuthorizedAsync(
        GroupActivityCompletionsQuery query,
        CancellationToken cancellationToken)
    {
        if (await groupRepository.FindVisibleToUserAsync(
                query.GroupId,
                query.UserId,
                cancellationToken) is null)
        {
            throw new NotFoundException("not_found", "Recurso não encontrado");
        }

        if (!await dbContext.Activities
                .AsNoTracking()
                .AnyAsync(
                    activity => activity.Id == query.ActivityId
                        && activity.GroupId == query.GroupId
                        && activity.Status == Questify.Domain.ValueObjects.ActivityStatus.Active,
                    cancellationToken))
        {
            throw new NotFoundException("not_found", "Recurso não encontrado");
        }
    }

    private Task<List<GroupActivityCompletionResponse>> QueryCompletionsAsync(
        GroupActivityCompletionsQuery query,
        CancellationToken cancellationToken) =>
        (from completion in dbContext.ActivityCompletions.AsNoTracking()
         join activity in dbContext.Activities.AsNoTracking()
             on completion.ActivityId equals activity.Id
         join member in dbContext.GroupMembers.AsNoTracking()
             on completion.UserId equals member.UserId
         join user in dbContext.Users.AsNoTracking()
             on completion.UserId equals user.Id
         where activity.GroupId == query.GroupId
             && member.GroupId == query.GroupId
             && completion.ActivityId == query.ActivityId
         orderby completion.OccurrenceDate descending,
             completion.CompletedAt descending,
             completion.UserId
         select new GroupActivityCompletionResponse(
             completion.Id,
             completion.UserId,
             user.DisplayName,
             completion.OccurrenceDate,
             completion.CompletedAt,
             completion.XpAwarded))
        .ToListAsync(cancellationToken);
}
