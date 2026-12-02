using Microsoft.EntityFrameworkCore;
using Questify.Application.Abstractions;
using Questify.Domain.Entities;
using Questify.Infrastructure.Data;

namespace Questify.Infrastructure.Repositories;

public sealed class ProgressRepository(QuestifyDbContext dbContext) : IProgressRepository
{
    public Task<UserProgress?> FindForUpdateAsync(
        Guid userId,
        CancellationToken cancellationToken) =>
        dbContext.UserProgresses
            .FromSqlInterpolated(
                $"SELECT * FROM \"user_progress\" WHERE \"user_id\" = {userId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
}
