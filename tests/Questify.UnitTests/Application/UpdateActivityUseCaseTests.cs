using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.Services;
using Questify.Application.UseCases.Activities;
using Questify.Domain.Entities;
using Questify.Domain.Interfaces;
using Questify.Domain.Services;
using Questify.Domain.ValueObjects;
using Xunit;
using EvaluationResult = Questify.Application.DTOs.ActivityEvaluationResult;
using DomainEvaluationResult = Questify.Domain.Entities.ActivityEvaluationResult;

namespace Questify.UnitTests.Application;

public sealed class UpdateActivityUseCaseTests
{
    private static readonly DateTimeOffset FixedNow =
        new(2027, 1, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task UpdateOnlyRecurrence_RecalculatesXpWithoutCallingEvaluatorOrAddingEvaluation()
    {
        var userId = Guid.NewGuid();
        var repository = CreateRepository(userId);
        var evaluator = new FakeEvaluator();
        var unitOfWork = new FakeUnitOfWork();
        var useCase = CreateUseCase(userId, repository, evaluator, unitOfWork);

        var response = await useCase.ExecuteAsync(
            repository.Activity!.Id,
            Command(recurrence: new ActivityRecurrenceInput(
                RecurrenceType.Weekly,
                DateOnly.FromDateTime(FixedNow.UtcDateTime).AddDays(-5),
                null,
                [DayOfWeek.Monday],
                null)),
            CancellationToken.None);

        Assert.Equal(0, evaluator.CallCount);
        Assert.Equal(0, repository.AddEvaluationCallCount);
        Assert.Equal(1, unitOfWork.TransactionCallCount);
        Assert.NotEqual(repository.OriginalXp, response.XpReward);
        Assert.Null(response.Evaluation);
        Assert.Equal(DateOnly.FromDateTime(FixedNow.UtcDateTime).AddDays(1), response.Recurrence.StartDate);
    }

    [Fact]
    public async Task UpdateGroupActivity_PreservesGroupScope()
    {
        var userId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var repository = CreateRepository(userId, groupId);
        var useCase = CreateUseCase(userId, repository, new FakeEvaluator(), new FakeUnitOfWork());

        await useCase.ExecuteAsync(
            repository.Activity.Id,
            Command(recurrence: new ActivityRecurrenceInput(
                RecurrenceType.Weekly,
                DateOnly.FromDateTime(FixedNow.UtcDateTime).AddDays(-5),
                null,
                [DayOfWeek.Monday],
                null)),
            CancellationToken.None);

        Assert.Equal(groupId, repository.Activity.GroupId);
        Assert.Null(repository.Activity.OwnerUserId);
    }

    [Fact]
    public async Task UpdateWithRelevantInputChange_EvaluatesAndPersistsOneEvaluation()
    {
        var userId = Guid.NewGuid();
        var repository = CreateRepository(userId);
        var evaluator = new FakeEvaluator(new EvaluationResult(
            4, 2, "Ajustado.", 0.9m, "Fake", "fake-1", "v1"));
        var useCase = CreateUseCase(userId, repository, evaluator, new FakeUnitOfWork());

        var response = await useCase.ExecuteAsync(
            repository.Activity!.Id,
            Command(title: "Novo título", weight: 5),
            CancellationToken.None);

        Assert.Equal(1, evaluator.CallCount);
        Assert.Equal(1, repository.AddEvaluationCallCount);
        Assert.Equal("Novo título", response.Title);
        Assert.Equal(4, response.Weight);
        Assert.NotNull(response.Evaluation);
    }

    [Fact]
    public async Task UpdateWhenEvaluatorFails_PreservesEntityAndHistory()
    {
        var userId = Guid.NewGuid();
        var repository = CreateRepository(userId);
        var originalTitle = repository.Activity!.Title;
        var originalEvaluationCount = repository.Evaluations.Count;
        var unitOfWork = new FakeUnitOfWork();
        var useCase = CreateUseCase(
            userId,
            repository,
            new FakeEvaluator(new ExternalServiceUnavailableException(
                "ai_evaluation_unavailable", "Indisponível.")),
            unitOfWork);

        await Assert.ThrowsAsync<ExternalServiceUnavailableException>(() =>
            useCase.ExecuteAsync(
                repository.Activity.Id,
                Command(title: "Falha"),
                CancellationToken.None));

        Assert.Equal(originalTitle, repository.Activity.Title);
        Assert.Equal(originalEvaluationCount, repository.Evaluations.Count);
        Assert.Equal(0, unitOfWork.TransactionCallCount);
    }

    private static UpdateActivityUseCase CreateUseCase(
        Guid userId,
        FakeActivityRepository repository,
        IActivityEvaluator evaluator,
        FakeUnitOfWork unitOfWork) =>
        new(
            new FakeCurrentUser(userId),
            repository,
            new ActivityUpdateServices(
                new FakeUserRepository(User.Create(
                    "owner@example.com",
                    "owner",
                    "Owner",
                    "hash",
                    "America/Sao_Paulo",
                    FixedNow)),
                new ActivityEvaluationService(evaluator, new Questify.Application.Validators.ActivityEvaluationResultValidator())),
            unitOfWork,
            new FixedTimeProvider(FixedNow));

    private static FakeActivityRepository CreateRepository(Guid userId, Guid? groupId = null)
    {
        var recurrence = new ActivityRecurrenceInput(
            RecurrenceType.Daily,
            DateOnly.FromDateTime(FixedNow.UtcDateTime),
            null,
            [],
            null);
        var command = Command(recurrence: recurrence);
        var rule = recurrence.ToRule(DateOnly.FromDateTime(FixedNow.UtcDateTime));
        var identity = groupId is null
            ? new ActivityIdentity(userId, userId)
            : new ActivityIdentity(null, userId, groupId);
        var activity = Activity.Create(
            new ActivityDraft(
                identity,
                new ActivityDetails(
                    command.Title,
                    command.Description,
                    command.Category,
                    Weight.Create(command.Weight),
                    Difficulty.Create(command.Difficulty)),
                new ActivitySchedule(command.EstimatedDurationMinutes, 12, rule)),
            FixedNow);
        var hash = ActivityInputHashCalculator.Calculate(new ActivityInputHashData(
            command.Title,
            command.Description,
            command.Category,
            command.EstimatedDurationMinutes,
            command.Weight,
            command.Difficulty,
            "v1"));
        var evaluation = ActivityEvaluation.Create(
            new ActivityEvaluationDraft(
                new ActivityEvaluationValues(3, 3, 3, 3, false),
                new ActivityEvaluationMetadata("Valid.", 1m, "Fake", "fake-1", "v1"),
                new DomainEvaluationResult(hash, 12)),
            FixedNow);
        return new FakeActivityRepository(activity, evaluation);
    }

    private static UpdateActivityCommand Command(
        string title = "Estudar C#",
        int weight = 3,
        ActivityRecurrenceInput? recurrence = null) =>
        new(
            title,
            "Descrição",
            ActivityCategory.Studies,
            60,
            weight,
            3,
            recurrence ?? new ActivityRecurrenceInput(
                RecurrenceType.Daily,
                DateOnly.FromDateTime(FixedNow.UtcDateTime),
                null,
                [],
                null));

    private sealed class FakeEvaluator : IActivityEvaluator
    {
        private readonly EvaluationResult? result;
        private readonly Exception? exception;

        public FakeEvaluator(EvaluationResult? result = null, Exception? exception = null)
        {
            this.result = result ?? new EvaluationResult(3, 3, "Valid.", 1m, "Fake", "fake-1", "v1");
            this.exception = exception;
        }

        public FakeEvaluator(Exception exception)
            : this(result: null, exception: exception)
        {
        }

        public int CallCount { get; private set; }

        public Task<EvaluationResult> EvaluateAsync(
            ActivityEvaluationRequest request,
            CancellationToken cancellationToken)
        {
            CallCount++;
            return exception is null
                ? Task.FromResult(result!)
                : Task.FromException<EvaluationResult>(exception);
        }
    }

    private sealed class FakeActivityRepository(Activity activity, ActivityEvaluation evaluation)
        : IActivityRepository
    {
        public Activity Activity { get; } = activity;
        public ActivityEvaluation Evaluation { get; } = evaluation;
        public List<ActivityEvaluation> Evaluations { get; } = [evaluation];
        public int OriginalXp { get; } = activity.XpReward;
        public int AddEvaluationCallCount { get; private set; }

        public Task<int> CountActiveByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken) =>
            Task.FromResult(1);

        public Task<int> CountActiveByGroupAsync(Guid groupId, CancellationToken cancellationToken) =>
            Task.FromResult(0);

        public Task AddAsync(Activity activity, ActivityEvaluation evaluation, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task<Activity?> FindOwnedByIdAsync(Guid ownerUserId, Guid activityId, CancellationToken cancellationToken) =>
            Task.FromResult<Activity?>(
                activityId == Activity.Id
                && (ownerUserId == Activity.OwnerUserId
                    || (Activity.GroupId is not null && ownerUserId == Activity.CreatedByUserId))
                    ? Activity
                    : null);

        public Task<IReadOnlyList<Activity>> ListOwnedAsync(
            Guid ownerUserId,
            ActivityStatus? status,
            ActivityCategory? category,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Activity>>([]);

        public Task<IReadOnlyList<ActivityEvaluation>> ListEvaluationsAsync(
            Guid ownerUserId,
            Guid activityId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ActivityEvaluation>>(Evaluations);

        public Task<ActivityEvaluation?> FindLatestEvaluationAsync(
            Guid ownerUserId,
            Guid activityId,
            CancellationToken cancellationToken) =>
            Task.FromResult<ActivityEvaluation?>(Evaluations.OrderByDescending(x => x.CreatedAt).FirstOrDefault());

        public Task AddEvaluationAsync(
            Guid activityId,
            ActivityEvaluation evaluation,
            CancellationToken cancellationToken)
        {
            AddEvaluationCallCount++;
            Evaluations.Add(evaluation);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeUserRepository(User user) : IUserRepository
    {
        public Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult<User?>(user);

        public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken) => Task.FromResult(false);
        public Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken) => Task.FromResult(false);
        public Task<User?> FindByLoginAsync(string emailOrUsername, CancellationToken cancellationToken) => Task.FromResult<User?>(null);
        public Task<UserProgress?> FindProgressByUserIdAsync(Guid userId, CancellationToken cancellationToken) => Task.FromResult<UserProgress?>(null);
        public Task AddAsync(User user, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task AddProgressAsync(UserProgress progress, CancellationToken cancellationToken) => Task.CompletedTask;
        public UserRegistrationConflict? ClassifyRegistrationConflict(Exception exception) => null;
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int TransactionCallCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);

        public async Task ExecuteInTransactionAsync(
            Func<CancellationToken, Task> action,
            CancellationToken cancellationToken = default)
        {
            TransactionCallCount++;
            await action(cancellationToken);
        }
    }

    private sealed class FakeCurrentUser(Guid userId) : ICurrentUser
    {
        public Guid UserId { get; } = userId;
        public bool IsAuthenticated => true;
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
