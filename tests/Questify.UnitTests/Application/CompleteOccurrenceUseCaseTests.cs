using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.UseCases.Activities;
using Questify.Domain.Entities;
using Questify.Domain.Events;
using Questify.Domain.Interfaces;
using Questify.Domain.ValueObjects;
using Xunit;

namespace Questify.UnitTests.Application;

public sealed class CompleteOccurrenceUseCaseTests
{
    private static readonly DateTimeOffset FixedNow =
        new(2026, 12, 2, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ExecuteAsync_AwardsXpUpdatesProgressAndPublishesEvent()
    {
        var fixture = CompletionUseCaseFixture.ValidDailyActivity();

        var result = await fixture.UseCase.ExecuteAsync(
            new CompleteOccurrenceCommand(fixture.Activity.Id),
            CancellationToken.None);

        Assert.Equal(fixture.Activity.XpReward, result.XpAwarded);
        Assert.Equal(fixture.Activity.XpReward, fixture.Progress.TotalXp);
        Assert.Equal(1, fixture.Progress.CurrentStreak);
        Assert.Equal(fixture.Activity.Id, fixture.Completion!.ActivityId);
        fixture.Dispatcher.VerifyPublished<ActivityCompleted>();
    }

    [Fact]
    public async Task ExecuteAsync_UsesOneClockReadingForCompletionDateAndEvent()
    {
        var fixture = CompletionUseCaseFixture.ValidDailyActivity();

        await fixture.UseCase.ExecuteAsync(
            new CompleteOccurrenceCommand(fixture.Activity.Id),
            CancellationToken.None);

        Assert.Equal(1, fixture.Clock.CallCount);
    }

    [Fact]
    public async Task ExecuteAsync_WhenDailyCapIsReached_PersistsZeroXpWithoutLedgerEntry()
    {
        var fixture = CompletionUseCaseFixture.WithDailyXpUsed(500);

        var result = await fixture.UseCase.ExecuteAsync(
            new CompleteOccurrenceCommand(fixture.Activity.Id),
            CancellationToken.None);

        Assert.Equal(0, result.XpAwarded);
        Assert.True(result.XpCappedByDailyLimit);
        Assert.Empty(fixture.XpTransactions.Items);
        Assert.Equal(1, fixture.Progress.CurrentStreak);
    }

    [Fact]
    public async Task ExecuteAsync_WhenOccurrenceAlreadyCompleted_RejectsWithoutPartialEffects()
    {
        var fixture = CompletionUseCaseFixture.ValidDailyActivity();
        fixture.Completions.Existing = fixture.CompletionForToday();

        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            fixture.UseCase.ExecuteAsync(
                new CompleteOccurrenceCommand(fixture.Activity.Id),
                CancellationToken.None));

        Assert.Equal("occurrence_already_completed", exception.Code);
        Assert.Empty(fixture.XpTransactions.Items);
        Assert.Null(fixture.Completion);
        Assert.Empty(fixture.Dispatcher.PublishedEvents);
    }

    [Fact]
    public async Task ExecuteAsync_WhenUniqueOccurrenceRaceIsTranslated_DoesNotRetry()
    {
        var fixture = CompletionUseCaseFixture.ValidDailyActivity();
        fixture.UnitOfWork.Exception = new ConflictException(
            "occurrence_already_completed",
            "A ocorrência já foi concluída.");

        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            fixture.UseCase.ExecuteAsync(
                new CompleteOccurrenceCommand(fixture.Activity.Id),
                CancellationToken.None));

        Assert.Equal("occurrence_already_completed", exception.Code);
        Assert.Equal(1, fixture.UnitOfWork.TransactionCallCount);
    }

    [Fact]
    public async Task ExecuteAsync_WhenActivityIsArchived_RejectsAsArchived()
    {
        var fixture = CompletionUseCaseFixture.ValidDailyActivity();
        fixture.Activity.Archive(FixedNow);

        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            fixture.UseCase.ExecuteAsync(
                new CompleteOccurrenceCommand(fixture.Activity.Id),
                CancellationToken.None));

        Assert.Equal("activity_archived", exception.Code);
        Assert.Equal(0, fixture.UnitOfWork.TransactionCallCount);
    }

    [Fact]
    public async Task ExecuteAsync_WhenActivityIsArchivedAfterPreparation_RejectsWithoutPersisting()
    {
        var fixture = CompletionUseCaseFixture.ValidDailyActivity();
        fixture.UnitOfWork.BeforeAction = () => fixture.Activity.Archive(FixedNow);

        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            fixture.UseCase.ExecuteAsync(
                new CompleteOccurrenceCommand(fixture.Activity.Id),
                CancellationToken.None));

        Assert.Equal("activity_archived", exception.Code);
        Assert.Null(fixture.Completion);
        Assert.Empty(fixture.XpTransactions.Items);
    }

    [Fact]
    public async Task ExecuteAsync_WhenActivityIsMissing_RejectsAsNotFound()
    {
        var fixture = CompletionUseCaseFixture.ValidDailyActivity();
        fixture.Activities.Activity = null;

        var exception = await Assert.ThrowsAsync<NotFoundException>(() =>
            fixture.UseCase.ExecuteAsync(
                new CompleteOccurrenceCommand(fixture.Activity.Id),
                CancellationToken.None));

        Assert.Equal("activity_not_found", exception.Code);
    }

    [Fact]
    public async Task ExecuteAsync_WhenActivityBelongsToAnotherUser_RejectsAsNotFound()
    {
        var fixture = CompletionUseCaseFixture.ValidDailyActivity();
        var foreignActivity = Activity.Create(
            fixture.ActivityDraft(Guid.NewGuid()),
            FixedNow);
        fixture.Activities.Activity = foreignActivity;

        var exception = await Assert.ThrowsAsync<NotFoundException>(() =>
            fixture.UseCase.ExecuteAsync(
                new CompleteOccurrenceCommand(foreignActivity.Id),
                CancellationToken.None));

        Assert.Equal("activity_not_found", exception.Code);
    }

    [Fact]
    public async Task ExecuteAsync_WhenOccurrenceIsUnavailable_RejectsBeforeTransaction()
    {
        var fixture = CompletionUseCaseFixture.WithUnavailableWeeklyActivity();

        var exception = await Assert.ThrowsAsync<Questify.Domain.Exceptions.DomainException>(() =>
            fixture.UseCase.ExecuteAsync(
                new CompleteOccurrenceCommand(fixture.Activity.Id),
                CancellationToken.None));

        Assert.Equal("occurrence_not_available", exception.Code);
        Assert.Equal(0, fixture.UnitOfWork.TransactionCallCount);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTransactionFails_DoesNotPublishOrExposePartialResult()
    {
        var fixture = CompletionUseCaseFixture.ValidDailyActivity();
        fixture.UnitOfWork.Exception = new InvalidOperationException("transaction failed");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            fixture.UseCase.ExecuteAsync(
                new CompleteOccurrenceCommand(fixture.Activity.Id),
                CancellationToken.None));

        Assert.Null(fixture.Completion);
        Assert.Empty(fixture.Dispatcher.PublishedEvents);
    }

    [Fact]
    public async Task ExecuteAsync_RetriesConcurrencyConflictAtMostThreeTimes()
    {
        var fixture = CompletionUseCaseFixture.ValidDailyActivity();
        fixture.UnitOfWork.ConcurrencyConflictsBeforeSuccess = 2;

        var result = await fixture.UseCase.ExecuteAsync(
            new CompleteOccurrenceCommand(fixture.Activity.Id),
            CancellationToken.None);

        Assert.Equal(fixture.Activity.XpReward, result.XpAwarded);
        Assert.Equal(3, fixture.UnitOfWork.TransactionCallCount);
        Assert.Equal(3, fixture.ProgressRepository.FindCallCount);
    }

    [Fact]
    public async Task ExecuteAsync_WhenConcurrencyNeverSucceeds_ReturnsStableConflict()
    {
        var fixture = CompletionUseCaseFixture.ValidDailyActivity();
        fixture.UnitOfWork.ConcurrencyConflictsBeforeSuccess = 3;

        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            fixture.UseCase.ExecuteAsync(
                new CompleteOccurrenceCommand(fixture.Activity.Id),
                CancellationToken.None));

        Assert.Equal("concurrency_conflict", exception.Code);
        Assert.Equal(
            "Não foi possível concluir a ocorrência devido a um conflito de concorrência.",
            exception.Message);
        Assert.Equal(3, fixture.UnitOfWork.TransactionCallCount);
        Assert.Empty(fixture.Dispatcher.PublishedEvents);
    }

    [Fact]
    public async Task ExecuteAsync_WhenDispatcherFails_LeavesCommittedDataIntact()
    {
        var fixture = CompletionUseCaseFixture.ValidDailyActivity();
        fixture.Dispatcher.Exception = new InvalidOperationException("dispatcher failed");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            fixture.UseCase.ExecuteAsync(
                new CompleteOccurrenceCommand(fixture.Activity.Id),
                CancellationToken.None));

        Assert.NotNull(fixture.Completion);
        Assert.Single(fixture.XpTransactions.Items);
        Assert.Equal(fixture.Activity.XpReward, fixture.Progress.TotalXp);
    }
}

internal sealed class CompletionUseCaseFixture
{
    private static readonly DateTimeOffset FixedNow =
        new(2026, 12, 2, 15, 0, 0, TimeSpan.Zero);

    private CompletionUseCaseFixture(
        FakeCurrentUser currentUser,
        FakeUserRepository users,
        FakeActivityRepository activities,
        FakeProgressRepository progress,
        FakeCompletionRepository completions,
        FakeXpTransactionRepository xpTransactions,
        FakeUnitOfWork unitOfWork,
        FakeEventDispatcher dispatcher,
        Activity activity,
        UserProgress userProgress)
    {
        CurrentUser = currentUser;
        Users = users;
        Activities = activities;
        ProgressRepository = progress;
        Completions = completions;
        XpTransactions = xpTransactions;
        UnitOfWork = unitOfWork;
        Dispatcher = dispatcher;
        Activity = activity;
        Progress = userProgress;
        Clock = new FixedTimeProvider(FixedNow);
        var preparation = new CompletionPreparation(
            currentUser,
            users,
            activities,
            new CompletionClock(Clock));
        var persistence = new CompletionPersistence(
            activities,
            progress,
            completions,
            xpTransactions,
            unitOfWork);
        UseCase = new CompleteOccurrenceUseCase(
            preparation,
            new CompletionRetryService(persistence),
            dispatcher);
    }

    public CompleteOccurrenceUseCase UseCase { get; }
    public Activity Activity { get; private set; }
    public UserProgress Progress { get; }
    public FakeCurrentUser CurrentUser { get; }
    public FakeUserRepository Users { get; }
    public FakeActivityRepository Activities { get; }
    public FakeProgressRepository ProgressRepository { get; }
    public FakeCompletionRepository Completions { get; }
    public FakeXpTransactionRepository XpTransactions { get; }
    public FakeUnitOfWork UnitOfWork { get; }
    public FakeEventDispatcher Dispatcher { get; }
    public FixedTimeProvider Clock { get; }
    public ActivityCompletion? Completion => Completions.Added;

    public static CompletionUseCaseFixture ValidDailyActivity()
    {
        var userId = Guid.NewGuid();
        var user = User.Create(
            "owner@example.com",
            "owner",
            "Owner",
            "hash",
            "UTC",
            FixedNow);
        var progress = UserProgress.Create(userId, FixedNow);
        var activity = Activity.Create(
            new ActivityDraft(
                new ActivityIdentity(userId, userId),
                new ActivityDetails(
                    "Study",
                    "Description",
                    ActivityCategory.Studies,
                    Weight.Create(3),
                    Difficulty.Create(3)),
                new ActivitySchedule(
                    30,
                    25,
                    RecurrenceRule.Create(
                        RecurrenceType.Daily,
                        DateOnly.FromDateTime(FixedNow.UtcDateTime),
                        null,
                        [],
                        null,
                        DateOnly.FromDateTime(FixedNow.UtcDateTime)))),
            FixedNow);

        var currentUser = new FakeCurrentUser(userId);
        var users = new FakeUserRepository(user);
        var activities = new FakeActivityRepository { Activity = activity };
        var progressRepository = new FakeProgressRepository { Progress = progress };
        return new CompletionUseCaseFixture(
            currentUser,
            users,
            activities,
            progressRepository,
            new FakeCompletionRepository(),
            new FakeXpTransactionRepository(),
            new FakeUnitOfWork(),
            new FakeEventDispatcher(),
            activity,
            progress);
    }

    public static CompletionUseCaseFixture WithDailyXpUsed(int used)
    {
        var fixture = ValidDailyActivity();
        fixture.Completions.XpUsed = used;
        return fixture;
    }

    public static CompletionUseCaseFixture WithUnavailableWeeklyActivity()
    {
        var fixture = ValidDailyActivity();
        fixture.Activities.Activity = Activity.Create(
            fixture.ActivityDraft(
                fixture.CurrentUser.UserId,
                RecurrenceRule.Create(
                    RecurrenceType.Weekly,
                    DateOnly.FromDateTime(FixedNow.UtcDateTime),
                    null,
                    [DayOfWeek.Monday],
                    null,
                    DateOnly.FromDateTime(FixedNow.UtcDateTime))),
            FixedNow);
        fixture.Activity = fixture.Activities.Activity;
        return fixture;
    }

    public ActivityDraft ActivityDraft(Guid? ownerUserId = null, RecurrenceRule? recurrenceRule = null) =>
        new(
            new ActivityIdentity(ownerUserId ?? CurrentUser.UserId, ownerUserId ?? CurrentUser.UserId),
            new ActivityDetails(
                "Study",
                "Description",
                ActivityCategory.Studies,
                Weight.Create(3),
                Difficulty.Create(3)),
            new ActivitySchedule(
                30,
                25,
                recurrenceRule ?? Activity.RecurrenceRule));

    public ActivityCompletion CompletionForToday() =>
        ActivityCompletion.Create(
            Activity.Id,
            CurrentUser.UserId,
            DateOnly.FromDateTime(FixedNow.UtcDateTime),
            FixedNow,
            DateOnly.FromDateTime(FixedNow.UtcDateTime),
            10,
            Activity.EstimatedDurationMinutes,
            Activity.Category);

    internal sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public int CallCount { get; private set; }

        public override DateTimeOffset GetUtcNow()
        {
            CallCount++;
            return utcNow;
        }
    }
}

internal sealed class FakeCurrentUser(Guid userId) : ICurrentUser
{
    public Guid UserId { get; } = userId;
    public bool IsAuthenticated => true;
}

internal sealed class FakeUserRepository : IUserRepository
{
    public FakeUserRepository(User user) => User = user;
    public User? User { get; set; }
    public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken) => Task.FromResult(false);
    public Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken) => Task.FromResult(false);
    public Task<User?> FindByLoginAsync(string emailOrUsername, CancellationToken cancellationToken) => Task.FromResult(User);
    public Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken) => Task.FromResult(User);
    public Task<UserProgress?> FindProgressByUserIdAsync(Guid userId, CancellationToken cancellationToken) => Task.FromResult<UserProgress?>(null);
    public Task AddAsync(User user, CancellationToken cancellationToken) => Task.CompletedTask;
    public Task AddProgressAsync(UserProgress progress, CancellationToken cancellationToken) => Task.CompletedTask;
    public UserRegistrationConflict? ClassifyRegistrationConflict(Exception exception) => null;
}

internal sealed class FakeActivityRepository : IActivityRepository
{
    public Activity? Activity { get; set; }
    public Task<int> CountActiveByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken) => Task.FromResult(0);
    public Task<int> CountActiveByGroupAsync(Guid groupId, CancellationToken cancellationToken) => Task.FromResult(0);
    public Task AddAsync(Activity activity, ActivityEvaluation evaluation, CancellationToken cancellationToken) => Task.CompletedTask;
    public Task<Activity?> FindOwnedByIdAsync(Guid ownerUserId, Guid activityId, CancellationToken cancellationToken) =>
        Task.FromResult(Activity?.OwnerUserId == ownerUserId && Activity.Id == activityId ? Activity : null);
    public Task<IReadOnlyList<Activity>> ListOwnedAsync(Guid ownerUserId, ActivityStatus? status, ActivityCategory? category, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Activity>>([]);
    public Task<IReadOnlyList<ActivityEvaluation>> ListEvaluationsAsync(Guid ownerUserId, Guid activityId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ActivityEvaluation>>([]);
    public Task<ActivityEvaluation?> FindLatestEvaluationAsync(Guid ownerUserId, Guid activityId, CancellationToken cancellationToken) =>
        Task.FromResult<ActivityEvaluation?>(null);
    public Task AddEvaluationAsync(Guid activityId, ActivityEvaluation evaluation, CancellationToken cancellationToken) => Task.CompletedTask;
}

internal sealed class FakeProgressRepository : IProgressRepository
{
    public UserProgress? Progress { get; init; }
    public int FindCallCount { get; private set; }
    public Task<UserProgress?> FindForUpdateAsync(Guid userId, CancellationToken cancellationToken)
    {
        FindCallCount++;
        return Task.FromResult(Progress);
    }
}

internal sealed class FakeCompletionRepository : ICompletionRepository
{
    public ActivityCompletion? Existing { get; set; }
    public ActivityCompletion? Added { get; private set; }
    public int XpUsed { get; set; }
    public Task AddAsync(ActivityCompletion completion, CancellationToken cancellationToken)
    {
        Added = completion;
        return Task.CompletedTask;
    }
    public Task<ActivityCompletion?> GetByOccurrenceAsync(Guid activityId, Guid userId, DateOnly occurrenceDate, CancellationToken cancellationToken) =>
        Task.FromResult(Existing);
    public Task<bool> ExistsAsync(Guid activityId, Guid userId, DateOnly occurrenceDate, CancellationToken cancellationToken) =>
        Task.FromResult(Existing is not null);
    public Task<int> SumXpAwardedOnLocalDateAsync(Guid userId, DateOnly localDate, CancellationToken cancellationToken) =>
        Task.FromResult(XpUsed);
    public Task<int> CountAsync(CompletionHistoryFilter filter, CancellationToken cancellationToken) => Task.FromResult(0);
    public Task<IReadOnlyList<ActivityCompletion>> ListAsync(CompletionHistoryFilter filter, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ActivityCompletion>>([]);
}

internal sealed class FakeXpTransactionRepository : IXpTransactionRepository
{
    public List<XpTransaction> Items { get; } = [];
    public Task AddAsync(XpTransaction transaction, CancellationToken cancellationToken)
    {
        Items.Add(transaction);
        return Task.CompletedTask;
    }
    public Task<int> CountAsync(XpTransactionHistoryFilter filter, CancellationToken cancellationToken) => Task.FromResult(0);
    public Task<IReadOnlyList<XpTransaction>> ListAsync(XpTransactionHistoryFilter filter, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<XpTransaction>>([]);
}

internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public Exception? Exception { get; set; }
    public Action? BeforeAction { get; set; }
    public int ConcurrencyConflictsBeforeSuccess { get; set; }
    public int TransactionCallCount { get; private set; }
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken = default)
    {
        TransactionCallCount++;
        if (Exception is not null)
        {
            throw Exception;
        }

        BeforeAction?.Invoke();
        await action(cancellationToken);
        if (ConcurrencyConflictsBeforeSuccess > 0)
        {
            ConcurrencyConflictsBeforeSuccess--;
            throw new ConflictException("concurrency_conflict", "transient");
        }
    }
}

internal sealed class FakeEventDispatcher : IEventDispatcher
{
    public Exception? Exception { get; set; }
    public List<object> PublishedEvents { get; } = [];
    public Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken cancellationToken)
    {
        if (Exception is not null)
        {
            return Task.FromException(Exception);
        }

        PublishedEvents.Add(domainEvent!);
        return Task.CompletedTask;
    }
    public void VerifyPublished<TEvent>() => Assert.Contains(PublishedEvents, item => item is TEvent);
}
