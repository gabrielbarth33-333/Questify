using Microsoft.EntityFrameworkCore;
using Questify.Domain.Entities;
using Questify.Domain.Interfaces;
using Questify.Infrastructure.Data;
using System.Diagnostics.CodeAnalysis;

namespace Questify.Infrastructure.Repositories;

public sealed class UserRepository(QuestifyDbContext dbContext) : IUserRepository
{
    public async Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken)
    {
        var normalizedEmail = NormalizeIdentity(email);
        return await dbContext.Users.AnyAsync(user => user.Email == normalizedEmail, cancellationToken);
    }

    public async Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken)
    {
        var normalizedUsername = NormalizeIdentity(username);
        return await dbContext.Users.AnyAsync(user => user.Username == normalizedUsername, cancellationToken);
    }

    public async Task<User?> FindByLoginAsync(string emailOrUsername, CancellationToken cancellationToken)
    {
        var normalizedLogin = NormalizeIdentity(emailOrUsername);

        return await dbContext.Users.SingleOrDefaultAsync(
            user => user.Email == normalizedLogin || user.Username == normalizedLogin,
            cancellationToken);
    }

    public Task AddAsync(User user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return dbContext.Users.AddAsync(user, cancellationToken).AsTask();
    }

    public Task AddProgressAsync(UserProgress progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(progress);
        return dbContext.UserProgresses.AddAsync(progress, cancellationToken).AsTask();
    }

    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "Identity values are normalized to lowercase by design.")]
    private static string NormalizeIdentity(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Value is required.", nameof(value));
        }

        return value.Trim().ToLowerInvariant();
    }
}
