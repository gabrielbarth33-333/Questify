using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.UseCases.Users;
using Questify.Domain.Entities;
using Questify.Domain.Interfaces;
using Xunit;

namespace Questify.UnitTests.Application;

public sealed class CurrentUserUseCaseTests
{
    [Fact]
    public async Task GetCurrentUserProfile_RejectsUnauthenticatedContext()
    {
        var repository = new FakeUserRepository();
        var useCase = new GetCurrentUserProfileUseCase(
            new FakeCurrentUser(Guid.Empty, false),
            repository);

        var exception = await Assert.ThrowsAsync<UnauthorizedException>(() => useCase.ExecuteAsync(CancellationToken.None));

        Assert.Equal("unauthorized", exception.Code);
        Assert.Equal("Autenticação obrigatória.", exception.Message);
    }

    [Fact]
    public async Task UpdateCurrentUserProfile_RejectsUnauthenticatedContext()
    {
        var repository = new FakeUserRepository();
        var useCase = new UpdateCurrentUserProfileUseCase(
            new FakeCurrentUser(Guid.Empty, false),
            repository,
            new FakeUnitOfWork(),
            new FixedTimeProvider(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero)));

        var exception = await Assert.ThrowsAsync<UnauthorizedException>(() => useCase.ExecuteAsync(
            new UpdateUserProfileCommand("Ana Silva", "America/Sao_Paulo"),
            CancellationToken.None));

        Assert.Equal("unauthorized", exception.Code);
        Assert.Equal("Autenticação obrigatória.", exception.Message);
    }

    [Fact]
    public async Task GetCurrentUserProgress_RejectsUnauthenticatedContext()
    {
        var repository = new FakeUserRepository();
        var useCase = new GetCurrentUserProgressUseCase(
            new FakeCurrentUser(Guid.Empty, false),
            repository,
            new FixedTimeProvider(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero)));

        var exception = await Assert.ThrowsAsync<UnauthorizedException>(() => useCase.ExecuteAsync(CancellationToken.None));

        Assert.Equal("unauthorized", exception.Code);
        Assert.Equal("Autenticação obrigatória.", exception.Message);
    }

    [Fact]
    public async Task GetCurrentUserProfile_ThrowsWhenUserDoesNotExist()
    {
        var currentUserId = Guid.NewGuid();
        var repository = new FakeUserRepository();
        var useCase = new GetCurrentUserProfileUseCase(
            new FakeCurrentUser(currentUserId, true),
            repository);

        var exception = await Assert.ThrowsAsync<NotFoundException>(() => useCase.ExecuteAsync(CancellationToken.None));

        Assert.Equal("user_not_found", exception.Code);
    }

    [Fact]
    public async Task GetCurrentUserProgress_ThrowsWhenProgressDoesNotExist()
    {
        var currentUserId = Guid.NewGuid();
        var repository = new FakeUserRepository
        {
            User = CreateUser(currentUserId, "America/Sao_Paulo")
        };
        var useCase = new GetCurrentUserProgressUseCase(
            new FakeCurrentUser(currentUserId, true),
            repository,
            new FixedTimeProvider(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero)));

        var exception = await Assert.ThrowsAsync<NotFoundException>(() => useCase.ExecuteAsync(CancellationToken.None));

        Assert.Equal("progress_not_found", exception.Code);
    }

    [Fact]
    public async Task GetCurrentUserProfile_MapsAllProfileFields()
    {
        var currentUserId = Guid.NewGuid();
        var user = CreateUser(currentUserId, "America/Sao_Paulo");
        var repository = new FakeUserRepository { User = user };
        var useCase = new GetCurrentUserProfileUseCase(
            new FakeCurrentUser(currentUserId, true),
            repository);

        var response = await useCase.ExecuteAsync(CancellationToken.None);

        Assert.Equal(user.Id, response.Id);
        Assert.Equal(user.Email, response.Email);
        Assert.Equal(user.Username, response.Username);
        Assert.Equal(user.DisplayName, response.DisplayName);
        Assert.Equal(user.TimeZoneId, response.TimeZoneId);
    }

    [Fact]
    public async Task UpdateCurrentUserProfile_UpdatesEditableFieldsAndPersistsOnce()
    {
        var currentUserId = Guid.NewGuid();
        var now = new DateTimeOffset(2026, 12, 1, 18, 30, 0, TimeSpan.Zero);
        var user = CreateUser(currentUserId, "America/Sao_Paulo");
        var previousEmail = user.Email;
        var previousUsername = user.Username;
        var previousPasswordHash = user.PasswordHash;
        var repository = new FakeUserRepository { User = user };
        var unitOfWork = new FakeUnitOfWork();

        var useCase = new UpdateCurrentUserProfileUseCase(
            new FakeCurrentUser(currentUserId, true),
            repository,
            unitOfWork,
            new FixedTimeProvider(now));

        var response = await useCase.ExecuteAsync(
            new UpdateUserProfileCommand("  Ana Silva Souza  ", " America/New_York "),
            CancellationToken.None);

        Assert.Equal(1, unitOfWork.SaveChangesCallCount);
        Assert.Equal(previousEmail, user.Email);
        Assert.Equal(previousUsername, user.Username);
        Assert.Equal(previousPasswordHash, user.PasswordHash);
        Assert.Equal("Ana Silva Souza", user.DisplayName);
        Assert.Equal("America/New_York", user.TimeZoneId);
        Assert.Equal(now.UtcDateTime, user.UpdatedAt);

        Assert.Equal(user.Id, response.Id);
        Assert.Equal(previousEmail, response.Email);
        Assert.Equal(previousUsername, response.Username);
        Assert.Equal("Ana Silva Souza", response.DisplayName);
        Assert.Equal("America/New_York", response.TimeZoneId);
    }

    [Fact]
    public async Task GetCurrentUserProgress_UsesLocalDateFromUserTimeZone()
    {
        var currentUserId = Guid.NewGuid();
        var utcNow = new DateTimeOffset(2026, 12, 1, 1, 0, 0, TimeSpan.Zero);
        var user = CreateUser(currentUserId, "America/Sao_Paulo");
        var progress = CreateProgress(currentUserId, 299L, 4, 7, new DateOnly(2026, 11, 29));
        var repository = new FakeUserRepository
        {
            User = user,
            Progress = progress
        };
        var useCase = new GetCurrentUserProgressUseCase(
            new FakeCurrentUser(currentUserId, true),
            repository,
            new FixedTimeProvider(utcNow));

        var response = await useCase.ExecuteAsync(CancellationToken.None);

        Assert.Equal(299L, response.TotalXp);
        Assert.Equal(2, response.Level);
        Assert.Equal(199L, response.XpIntoLevel);
        Assert.Equal(200L, response.XpForNextLevel);
        Assert.Equal(99.5m, response.ProgressPercent);
        Assert.Equal(4, response.CurrentStreak);
        Assert.Equal(7, response.LongestStreak);
    }

    private static User CreateUser(Guid userId, string timeZoneId)
    {
        var user = User.Create(
            "ana@example.com",
            "ana.silva",
            "Ana Silva",
            "hash-v1",
            timeZoneId,
            new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));

        OverrideProperty(user, nameof(User.Id), userId);
        return user;
    }

    private static UserProgress CreateProgress(
        Guid userId,
        long totalXp,
        int currentStreak,
        int longestStreak,
        DateOnly? lastActiveDate)
    {
        var progress = UserProgress.Create(userId, new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));

        OverrideProperty(progress, nameof(UserProgress.TotalXp), totalXp);
        OverrideProperty(progress, nameof(UserProgress.Level), 1);
        OverrideProperty(progress, nameof(UserProgress.CurrentStreak), currentStreak);
        OverrideProperty(progress, nameof(UserProgress.LongestStreak), longestStreak);
        OverrideProperty(progress, nameof(UserProgress.LastActiveDate), lastActiveDate);

        return progress;
    }

    private static void OverrideProperty<TValue>(object target, string propertyName, TValue value)
    {
        var property = target.GetType().GetProperty(propertyName)
            ?? throw new InvalidOperationException($"Property '{propertyName}' not found.");

        property.SetValue(target, value);
    }

    private sealed class FakeCurrentUser(Guid userId, bool isAuthenticated) : ICurrentUser
    {
        public Guid UserId { get; } = userId;

        public bool IsAuthenticated { get; } = isAuthenticated;
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveChangesCallCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCallCount++;
            return Task.FromResult(1);
        }

        public Task ExecuteInTransactionAsync(
            Func<CancellationToken, Task> action,
            CancellationToken cancellationToken = default) =>
            action(cancellationToken);
    }

    private sealed class FakeUserRepository : IUserRepository
    {
        public User? User { get; init; }

        public UserProgress? Progress { get; init; }

        public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken) => Task.FromResult(false);

        public Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken) => Task.FromResult(false);

        public Task<User?> FindByLoginAsync(string emailOrUsername, CancellationToken cancellationToken) => Task.FromResult<User?>(null);

        public Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult(User?.Id == userId ? User : null);

        public Task<UserProgress?> FindProgressByUserIdAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult(Progress?.UserId == userId ? Progress : null);

        public Task AddAsync(User user, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task AddProgressAsync(UserProgress progress, CancellationToken cancellationToken) => Task.CompletedTask;

        public UserRegistrationConflict? ClassifyRegistrationConflict(Exception exception) => null;
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}