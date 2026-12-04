using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.UseCases.Activities;
using Questify.Application.Validators;
using Questify.Application.Services;
using Questify.Domain.Entities;
using Questify.Domain.Services;
using Questify.Domain.ValueObjects;
using Xunit;
using EvaluationResult = Questify.Application.DTOs.ActivityEvaluationResult;

namespace Questify.UnitTests.Application;

public sealed class CreateActivityUseCaseTests
{
    private static readonly DateTimeOffset FixedNow =
        new(2027, 1, 1, 1, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ExecuteAsync_UsesInjectedTimeProviderForTimestampsAndDateHandling()
    {
        var repository = new FakeActivityRepository();
        var useCase = CreateUseCase(
            new FakeEvaluator(new EvaluationResult(3, 3, "Valid.", 1m, "Fake", "fake-1", "v1")),
            repository,
            new FakeUnitOfWork(),
            timeProvider: new FixedTimeProvider(FixedNow));

        var response = await useCase.ExecuteAsync(CreateCommand(), CancellationToken.None);

        Assert.Equal(FixedNow.UtcDateTime, repository.Activity!.CreatedAt);
        Assert.Equal(FixedNow.UtcDateTime, repository.Activity.UpdatedAt);
        Assert.Equal("Personal", response.Scope);
    }

    [Fact]
    public async Task Map_GroupActivity_EmitsGroupScopeAndGroupId()
    {
        var groupId = Guid.NewGuid();
        var activity = Activity.Create(
            ActivityDraft.ForGroup(
                groupId,
                Guid.NewGuid(),
                new ActivityDetails(
                    "Group activity",
                    null,
                    ActivityCategory.Health,
                    Weight.Create(1),
                    Difficulty.Create(1)),
                new ActivitySchedule(
                    30,
                    10,
                    RecurrenceRule.Create(
                        RecurrenceType.None,
                        new DateOnly(2027, 1, 1),
                        null,
                        null,
                        null,
                        new DateOnly(2027, 1, 1)))),
            FixedNow);

        var useCase = new ListActivitiesUseCase(
            new FakeCurrentUser(Guid.NewGuid()),
            new FakeActivityRepository { OwnedActivities = [activity] });

        var response = (await useCase.ExecuteAsync(
            ActivityStatus.Active,
            null,
            CancellationToken.None)).Single();

        Assert.Equal("Group", response.Scope);
        Assert.Equal(groupId, response.GroupId);
    }

    [Fact]
    public async Task ExecuteAsync_UsesAcceptedEvaluationValuesAndPersistsOneEvaluation()
    {
        var evaluator = new FakeEvaluator(new EvaluationResult(2, 4, "Ajustado.", 0.9m, "Fake", "fake-1", "v1"));
        var repository = new FakeActivityRepository();
        var unitOfWork = new FakeUnitOfWork();
        var useCase = CreateUseCase(evaluator, repository, unitOfWork);

        var response = await useCase.ExecuteAsync(CreateCommand(weight: 3, difficulty: 3), CancellationToken.None);

        Assert.Equal(2, response.Weight);
        Assert.Equal(4, response.Difficulty);
        Assert.True(response.Evaluation!.WasAdjusted);
        Assert.Equal(21, response.XpReward);
        Assert.Equal(1, evaluator.CallCount);
        Assert.Equal(1, repository.AddCallCount);
        Assert.Equal(1, unitOfWork.TransactionCallCount);
    }

    [Fact]
    public async Task ExecuteAsync_ComputesXpFromAcceptedValuesAndRecurrence()
    {
        var accepted = new EvaluationResult(5, 5, "Valid.", 1m, "Fake", "fake-1", "v1");
        var repository = new FakeActivityRepository();
        var useCase = CreateUseCase(new FakeEvaluator(accepted), repository, new FakeUnitOfWork());

        var response = await useCase.ExecuteAsync(CreateCommand(weight: 2, difficulty: 2), CancellationToken.None);

        Assert.Equal(
            XpCalculator.Calculate(
                Weight.Create(5),
                Difficulty.Create(5),
                CreateCommand().Recurrence.ToRule(DateOnly.FromDateTime(FixedNow.UtcDateTime))),
            response.XpReward);
    }

    [Fact]
    public async Task ExecuteAsync_WhenEvaluatorFails_DoesNotPersist()
    {
        var evaluator = new FakeEvaluator(
            new ExternalServiceUnavailableException("ai_evaluation_unavailable", "Indisponível."));
        var repository = new FakeActivityRepository();
        var unitOfWork = new FakeUnitOfWork();
        var useCase = CreateUseCase(evaluator, repository, unitOfWork);

        await Assert.ThrowsAsync<ExternalServiceUnavailableException>(() =>
            useCase.ExecuteAsync(CreateCommand(), CancellationToken.None));

        Assert.Equal(0, repository.AddCallCount);
        Assert.Equal(0, unitOfWork.TransactionCallCount);
    }

    [Fact]
    public async Task ExecuteAsync_WhenEvaluatorOutputIsInvalid_DoesNotPersist()
    {
        var evaluator = new FakeEvaluator(new EvaluationResult(0, 3, "Invalid.", 1m, "Fake", "fake-1", "v1"));
        var repository = new FakeActivityRepository();
        var unitOfWork = new FakeUnitOfWork();
        var useCase = CreateUseCase(evaluator, repository, unitOfWork);

        await Assert.ThrowsAsync<ValidationException>(() =>
            useCase.ExecuteAsync(CreateCommand(), CancellationToken.None));

        Assert.Equal(0, repository.AddCallCount);
        Assert.Equal(0, unitOfWork.TransactionCallCount);
    }

    [Fact]
    public async Task ExecuteAsync_WhenUserIsUnauthenticated_RejectsBeforePersistence()
    {
        var repository = new FakeActivityRepository();
        var unitOfWork = new FakeUnitOfWork();
        var useCase = CreateUseCase(
            new FakeEvaluator(new EvaluationResult(3, 3, "Valid.", 1m, "Fake", "fake-1", "v1")),
            repository,
            unitOfWork,
            currentUser: new FakeCurrentUser(Guid.NewGuid(), isAuthenticated: false));

        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            useCase.ExecuteAsync(CreateCommand(), CancellationToken.None));

        Assert.Equal(0, repository.AddCallCount);
        Assert.Equal(0, unitOfWork.TransactionCallCount);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTransactionCannotStart_DoesNotInvokePersistence()
    {
        var repository = new FakeActivityRepository();
        var unitOfWork = new FakeUnitOfWork { ThrowBeforeAction = true };
        var useCase = CreateUseCase(
            new FakeEvaluator(new EvaluationResult(3, 3, "Valid.", 1m, "Fake", "fake-1", "v1")),
            repository,
            unitOfWork);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            useCase.ExecuteAsync(CreateCommand(), CancellationToken.None));

        Assert.Equal(1, unitOfWork.TransactionCallCount);
        Assert.Equal(0, repository.AddCallCount);
    }

    [Fact]
    public async Task ExecuteAsync_UsesInjectedEvaluationValidator()
    {
        var validator = new StubEvaluationResultValidator();
        var repository = new FakeActivityRepository();
        var useCase = CreateUseCase(
            new FakeEvaluator(new EvaluationResult(3, 3, "Valid.", 1m, "Fake", "fake-1", "v1")),
            repository,
            new FakeUnitOfWork(),
            evaluationValidator: validator);

        await useCase.ExecuteAsync(CreateCommand(), CancellationToken.None);

        Assert.Equal(1, validator.CallCount);
    }

    [Fact]
    public async Task ExecuteAsync_WhenActiveLimitReached_DoesNotCallEvaluator()
    {
        var evaluator = new FakeEvaluator(        new EvaluationResult(3, 3, "Valid.", 1m, "Fake", "fake-1", "v1"));
        var repository = new FakeActivityRepository { ActiveCount = 100 };
        var useCase = CreateUseCase(evaluator, repository, new FakeUnitOfWork());

        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            useCase.ExecuteAsync(CreateCommand(), CancellationToken.None));

        Assert.Equal("activity_limit_reached", exception.Code);
        Assert.Equal(0, evaluator.CallCount);
    }

    [Fact]
    public async Task ExecuteAsync_UsesAuthenticatedUserForOwnerAndCreatorAndNormalizesHash()
    {
        var userId = Guid.NewGuid();
        var evaluator = new FakeEvaluator(new EvaluationResult(3, 3, "Valid.", null, " Fake ", " fake-1 ", " v1 "));
        var repository = new FakeActivityRepository();
        var useCase = CreateUseCase(evaluator, repository, new FakeUnitOfWork(), userId);

        await useCase.ExecuteAsync(CreateCommand(title: "  Estudar C#  "), CancellationToken.None);

        Assert.Equal(userId, repository.Activity!.OwnerUserId);
        Assert.Equal(userId, repository.Activity.CreatedByUserId);
        Assert.Equal(
            ActivityInputHashCalculator.Calculate(
                new ActivityInputHashData("Estudar C#", "Descrição", ActivityCategory.Studies, 60, 3, 3, "v1")),
            repository.Evaluation!.InputHash);
        Assert.Equal(DateTimeKind.Utc, repository.Activity.CreatedAt.Kind);
        Assert.Equal(DateTimeKind.Utc, repository.Activity.UpdatedAt.Kind);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsInvalidRequestBeforeCallingEvaluator()
    {
        var evaluator = new FakeEvaluator(new EvaluationResult(3, 3, "Valid.", 1m, "Fake", "fake-1", "v1"));
        var useCase = CreateUseCase(evaluator, new FakeActivityRepository(), new FakeUnitOfWork());

        await Assert.ThrowsAsync<ValidationException>(() =>
            useCase.ExecuteAsync(CreateCommand(title: "x"), CancellationToken.None));

        Assert.Equal(0, evaluator.CallCount);
    }

    [Fact]
    public void CreateActivityCommand_DoesNotExposeXpReward() =>
        Assert.Null(typeof(CreateActivityCommand).GetProperty("XpReward"));

    private static CreateActivityUseCase CreateUseCase(
        IActivityEvaluator evaluator,
        FakeActivityRepository repository,
        FakeUnitOfWork unitOfWork,
        Guid? userId = null,
        FakeCurrentUser? currentUser = null,
        IActivityEvaluationResultValidator? evaluationValidator = null,
        TimeProvider? timeProvider = null) =>
        new(
            currentUser ?? new FakeCurrentUser(userId ?? Guid.NewGuid()),
            repository,
            new ActivityEvaluationService(
                evaluator,
                evaluationValidator ?? new ActivityEvaluationResultValidator()),
            unitOfWork,
            timeProvider ?? new FixedTimeProvider(FixedNow));

    private static CreateActivityCommand CreateCommand(
        string title = "Estudar C#",
        int weight = 3,
        int difficulty = 3) =>
        new(
            title,
            "Descrição",
            ActivityCategory.Studies,
            60,
            weight,
            difficulty,
            new ActivityRecurrenceInput(
                RecurrenceType.Daily,
                new DateOnly(2027, 1, 2),
                null,
                [],
                null));

    private sealed class FakeEvaluator : IActivityEvaluator
    {
        private readonly EvaluationResult? result;
        private readonly Exception? exception;

        public FakeEvaluator(EvaluationResult result) => this.result = result;

        public FakeEvaluator(Exception exception) => this.exception = exception;

        public int CallCount { get; private set; }

        public Task<EvaluationResult> EvaluateAsync(
            ActivityEvaluationRequest request,
            CancellationToken cancellationToken)
        {
            CallCount++;
            if (exception is not null)
            {
                return Task.FromException<EvaluationResult>(exception);
            }

            return Task.FromResult(result!);
        }
    }

    private sealed class FakeActivityRepository : IActivityRepository
    {
        public int ActiveCount { get; init; }

        public int AddCallCount { get; private set; }

        public Activity? Activity { get; private set; }

        public ActivityEvaluation? Evaluation { get; private set; }

        public IReadOnlyList<Activity> OwnedActivities { get; init; } = [];

        public Task<int> CountActiveByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken) =>
            Task.FromResult(ActiveCount);

        public Task<int> CountActiveByGroupAsync(Guid groupId, CancellationToken cancellationToken) =>
            Task.FromResult(0);

        public Task AddAsync(Activity activity, ActivityEvaluation evaluation, CancellationToken cancellationToken)
        {
            AddCallCount++;
            Activity = activity;
            Evaluation = evaluation;
            return Task.CompletedTask;
        }

        public Task<Activity?> FindOwnedByIdAsync(Guid ownerUserId, Guid activityId, CancellationToken cancellationToken) =>
            Task.FromResult<Activity?>(null);

        public Task<IReadOnlyList<Activity>> ListVisibleGroupActivitiesAsync(
            Guid groupId,
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Activity>>([]);

        public Task<Activity?> FindGroupActivityForMemberAsync(
            Guid groupId,
            Guid activityId,
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult<Activity?>(null);

        public Task<Activity?> FindGroupActivityForLeaderAsync(
            Guid groupId,
            Guid activityId,
            Guid leaderUserId,
            CancellationToken cancellationToken) =>
            Task.FromResult<Activity?>(null);

        public Task LockGroupAsync(Guid groupId, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<IReadOnlyList<Activity>> ListOwnedAsync(
            Guid ownerUserId,
            ActivityStatus? status,
            ActivityCategory? category,
            CancellationToken cancellationToken) =>
            Task.FromResult(OwnedActivities);

        public Task<IReadOnlyList<ActivityEvaluation>> ListEvaluationsAsync(
            Guid ownerUserId,
            Guid activityId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ActivityEvaluation>>([]);

        public Task<ActivityEvaluation?> FindLatestEvaluationAsync(
            Guid ownerUserId,
            Guid activityId,
            CancellationToken cancellationToken) =>
            Task.FromResult<ActivityEvaluation?>(null);

        public Task AddEvaluationAsync(
            Guid activityId,
            ActivityEvaluation evaluation,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public bool ThrowBeforeAction { get; init; }

        public int TransactionCallCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(1);

        public async Task ExecuteInTransactionAsync(
            Func<CancellationToken, Task> action,
            CancellationToken cancellationToken = default)
        {
            TransactionCallCount++;
            if (ThrowBeforeAction)
            {
                throw new InvalidOperationException("Transaction failed.");
            }

            await action(cancellationToken);
        }
    }

    private sealed class FakeCurrentUser(Guid userId, bool isAuthenticated = true) : ICurrentUser
    {
        public Guid UserId { get; } = userId;

        public bool IsAuthenticated => isAuthenticated;
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class StubEvaluationResultValidator : IActivityEvaluationResultValidator
    {
        public int CallCount { get; private set; }

        public EvaluationResult ValidateAndNormalize(EvaluationResult result)
        {
            CallCount++;
            return result;
        }
    }
}
