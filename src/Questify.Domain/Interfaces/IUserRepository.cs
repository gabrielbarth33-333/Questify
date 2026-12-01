using Questify.Domain.Entities;

namespace Questify.Domain.Interfaces;

public enum UserRegistrationConflict
{
    Email,
    Username
}

public interface IUserRepository
{
    Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken);

    Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken);

    Task<User?> FindByLoginAsync(string emailOrUsername, CancellationToken cancellationToken);

    Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken);

    Task<UserProgress?> FindProgressByUserIdAsync(Guid userId, CancellationToken cancellationToken);

    Task AddAsync(User user, CancellationToken cancellationToken);

    Task AddProgressAsync(UserProgress progress, CancellationToken cancellationToken);

    UserRegistrationConflict? ClassifyRegistrationConflict(Exception exception);
}
