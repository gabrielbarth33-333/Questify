using Questify.Application.Abstractions;

namespace Questify.Infrastructure.Data;

public sealed class UnitOfWork(QuestifyDbContext dbContext) : IUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
