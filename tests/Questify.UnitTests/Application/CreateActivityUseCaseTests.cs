using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.UseCases.Activities;
using Questify.Domain.Entities;
using Questify.Domain.Services;
using Questify.Domain.ValueObjects;
using Xunit;
using EvaluationResult = Questify.Application.DTOs.ActivityEvaluationResult;

namespace Questify.UnitTests.Application;

public sealed class CreateActivityUseCaseTests
{
    private static readonly DateTimeOffset FixedNow =
        new(2026, 12, 1, 21, 0, 0, TimeSpan.FromHours(-3));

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
        Assert.Equal(FixedNow.UtcDateTime, repository.Activity.CreatedAt);
        Assert.Equal(FixedNow.UtcDateTime, repository.Activity.UpdatedAt);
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
        Guid? userId = null) =>
        new(
            new FakeCurrentUser(userId ?? Guid.NewGuid()),
            repository,
            evaluator,
            unitOfWork,
            new FixedTimeProvider(FixedNow));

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
                new DateOnly(2026, 12, 2),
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

        public Task<int> CountActiveByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken) =>
            Task.FromResult(ActiveCount);

        public Task AddAsync(Activity activity, ActivityEvaluation evaluation, CancellationToken cancellationToken)
        {
            AddCallCount++;
            Activity = activity;
            Evaluation = evaluation;
            return Task.CompletedTask;
        }

        public Task<Activity?> FindOwnedByIdAsync(Guid ownerUserId, Guid activityId, CancellationToken cancellationToken) =>
            Task.FromResult<Activity?>(null);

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
            Task.FromResult<IReadOnlyList<ActivityEvaluation>>([]);

        public Task<ActivityEvaluation?> FindLatestEvaluationAsync(
            Guid ownerUserId,
            Guid activityId,
            CancellationToken cancellationToken) =>
            Task.FromResult<ActivityEvaluation?>(null);

        public Task AddEvaluationAsync(ActivityEvaluation evaluation, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int TransactionCallCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(1);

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

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
