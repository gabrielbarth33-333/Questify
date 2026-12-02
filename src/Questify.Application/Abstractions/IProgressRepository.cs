using Questify.Domain.Entities;

namespace Questify.Application.Abstractions;

public interface IProgressRepository
{
    Task<UserProgress?> FindForUpdateAsync(
        Guid userId,
        CancellationToken cancellationToken);
}
