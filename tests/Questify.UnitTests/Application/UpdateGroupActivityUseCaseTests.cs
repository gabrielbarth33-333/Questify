using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.Services;
using Questify.Application.UseCases.Groups;
using Questify.Domain.Entities;
using Questify.Domain.Interfaces;
using Questify.Domain.Services;
using Questify.Domain.ValueObjects;
using Xunit;
using EvaluationResult = Questify.Application.DTOs.ActivityEvaluationResult;
using DomainEvaluationResult = Questify.Domain.Entities.ActivityEvaluationResult;

namespace Questify.UnitTests.Application;

public sealed class UpdateGroupActivityUseCaseTests
{
    [Fact]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506")]
    public async Task UpdateOnlyRecurrence_UsesGroupTomorrowWithoutCallingEvaluator()
    {
        var userId = Guid.NewGuid();
        var group = Group.Create("Grupo", null, "America/Sao_Paulo", FixedNow);
        var activity = Activity.Create(
            ActivityDraft.ForGroup(
                group.Id,
                userId,
                new ActivityDetails("Tarefa", "Descrição", ActivityCategory.Studies,
                    Weight.Create(3), Difficulty.Create(3)),
                new ActivitySchedule(30, 12,
                    RecurrenceRule.Create(RecurrenceType.Daily, new DateOnly(2027, 1, 9),
                        null, [], null, new DateOnly(2027, 1, 9)))),
            FixedNow);
        var repository = new FakeActivityRepository(activity);
        var evaluator = new FakeEvaluator();
        var useCase = new UpdateGroupActivityUseCase(
            new CurrentUser(userId),
            new GroupActivityUpdateDependencies(
                repository,
                new ActivityEvaluationService(evaluator,
                    new Questify.Application.Validators.ActivityEvaluationResultValidator()),
                new GroupActivityAccessService(new GroupRepository(group),
                    new MemberRepository(group.Id, userId))),
            new UnitOfWork(),
            new FixedTimeProvider(FixedNow));

        var response = await useCase.ExecuteAsync(
            new GroupActivityUpdateRequest(group.Id, activity.Id,
                new UpdateActivityCommand("Tarefa", "Descrição", ActivityCategory.Studies,
                30, 3, 3,
                new ActivityRecurrenceInput(RecurrenceType.Daily, new DateOnly(2027, 1, 1),
                    null, [], null))),
            CancellationToken.None);

        Assert.Equal(0, evaluator.Calls);
        Assert.Equal(new DateOnly(2027, 1, 10), response.Recurrence.StartDate);
    }

    [Fact]
    public async Task Update_UsesActivityAndEvaluationStateReadAfterGroupLock()
    {
        var userId = Guid.NewGuid();
        var group = Group.Create("Grupo", null, "UTC", FixedNow);
        var staleActivity = CreateActivity(group.Id, userId, "Antiga");
        var currentActivity = CreateActivity(group.Id, userId, "Atual");
        var command = Command("Atualizada");
        var staleEvaluation = CreateEvaluation(command);
        var repository = new FakeActivityRepository(
            staleActivity, currentActivity, staleEvaluation, null);
        var evaluator = new FakeEvaluator();
        var useCase = CreateUseCase(userId, group, repository, evaluator);

        var response = await useCase.ExecuteAsync(
            new GroupActivityUpdateRequest(group.Id, currentActivity.Id, command),
            CancellationToken.None);

        Assert.Equal(1, evaluator.Calls);
        Assert.Equal("Atualizada", response.Title);
        Assert.Equal("Atualizada", currentActivity.Title);
        Assert.NotNull(response.Evaluation);
    }

    [Fact]
    public async Task Update_WithNullRecurrence_ReturnsValidationError()
    {
        var userId = Guid.NewGuid();
        var group = Group.Create("Grupo", null, "UTC", FixedNow);
        var activity = CreateActivity(group.Id, userId, "Tarefa");
        var useCase = CreateUseCase(userId, group, new FakeActivityRepository(activity), new FakeEvaluator());

        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            useCase.ExecuteAsync(
                new GroupActivityUpdateRequest(group.Id, activity.Id,
                    new UpdateActivityCommand("Tarefa", "Descrição", ActivityCategory.Studies,
                    30, 3, 3, null!))
                ,
                CancellationToken.None));

        Assert.Equal("validation_error", exception.Code);
    }

    private static Activity CreateActivity(Guid groupId, Guid userId, string title) =>
        Activity.Create(
            ActivityDraft.ForGroup(
                groupId,
                userId,
                new ActivityDetails(title, "Descrição", ActivityCategory.Studies,
                    Weight.Create(3), Difficulty.Create(3)),
                new ActivitySchedule(30, 12,
                    RecurrenceRule.Create(RecurrenceType.Daily, new DateOnly(2027, 1, 9),
                        null, [], null, new DateOnly(2027, 1, 9)))),
            FixedNow);

    private static UpdateActivityCommand Command(string title) =>
        new(title, "Descrição", ActivityCategory.Studies, 30, 3, 3,
            new ActivityRecurrenceInput(RecurrenceType.Daily, new DateOnly(2027, 1, 10),
                null, [], null));

    private static ActivityEvaluation CreateEvaluation(UpdateActivityCommand command)
    {
        var hash = ActivityInputHashCalculator.Calculate(new ActivityInputHashData(
            command.Title, command.Description, command.Category,
            command.EstimatedDurationMinutes, command.Weight, command.Difficulty, "v1"));
        return ActivityEvaluation.Create(
            new ActivityEvaluationDraft(
                new ActivityEvaluationValues(command.Weight, command.Difficulty,
                    command.Weight, command.Difficulty, false),
                new ActivityEvaluationMetadata("ok", 1, "fake", "fake", "v1"),
                new DomainEvaluationResult(hash, 12)),
            FixedNow);
    }

    private static UpdateGroupActivityUseCase CreateUseCase(
        Guid userId,
        Group group,
        FakeActivityRepository repository,
        FakeEvaluator evaluator) =>
        new(
            new CurrentUser(userId),
            new GroupActivityUpdateDependencies(
                repository,
                new ActivityEvaluationService(evaluator,
                    new Questify.Application.Validators.ActivityEvaluationResultValidator()),
                new GroupActivityAccessService(new GroupRepository(group),
                    new MemberRepository(group.Id, userId))),
            new UnitOfWork(),
            new FixedTimeProvider(FixedNow));

    private static readonly DateTimeOffset FixedNow =
        new(2027, 1, 10, 1, 0, 0, TimeSpan.Zero);

    private sealed class CurrentUser(Guid id) : ICurrentUser
    {
        public Guid UserId { get; } = id;
        public bool IsAuthenticated => true;
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class FakeEvaluator : IActivityEvaluator
    {
        public int Calls { get; private set; }

        public Task<EvaluationResult> EvaluateAsync(
            ActivityEvaluationRequest request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new EvaluationResult(
                3, 3, "ok", 1, "fake", "fake", "v1"));
        }
    }

    private sealed class UnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(1);

        public Task ExecuteInTransactionAsync(
            Func<CancellationToken, Task> action,
            CancellationToken cancellationToken = default) => action(cancellationToken);
    }

    private sealed class GroupRepository(Group group) : IGroupRepository
    {
        public Task<Group?> FindActiveByIdAsync(Guid id, CancellationToken token) =>
            Task.FromResult<Group?>(id == group.Id ? group : null);
        public Task<int> CountActiveMembershipsAsync(Guid id, CancellationToken token) => Task.FromResult(0);
        public Task AddAsync(Group value, CancellationToken token) => Task.CompletedTask;
        public Task UpdateAsync(Group value, CancellationToken token) => Task.CompletedTask;
        public Task<Group?> FindVisibleToUserAsync(Guid id, Guid userId, CancellationToken token) =>
            Task.FromResult<Group?>(id == group.Id ? group : null);
        public Task<IReadOnlyList<GroupResponse>> ListVisibleAsync(Guid id, CancellationToken token) =>
            Task.FromResult<IReadOnlyList<GroupResponse>>([]);
    }

    private sealed class MemberRepository(Guid groupId, Guid userId) : IGroupMemberRepository
    {
        public Task<GroupMember?> FindMemberAsync(Guid id, Guid user, CancellationToken token) =>
            Task.FromResult<GroupMember?>(id == groupId && user == userId
                ? GroupMember.CreateLeader(groupId, userId, FixedNow) : null);
        public Task<IReadOnlyList<GroupMemberResponse>> ListMembersAsync(Guid id, CancellationToken token) =>
            Task.FromResult<IReadOnlyList<GroupMemberResponse>>([]);
        public Task<int> CountMembersAsync(Guid id, CancellationToken token) => Task.FromResult(1);
        public Task LockGroupAsync(Guid id, CancellationToken token) => Task.CompletedTask;
        public Task AddAsync(GroupMember member, CancellationToken token) => Task.CompletedTask;
        public Task RemoveAsync(GroupMember member, CancellationToken token) => Task.CompletedTask;
    }

    private sealed class FakeActivityRepository(
        Activity activity,
        Activity? lockedActivity = null,
        ActivityEvaluation? evaluationBeforeLock = null,
        ActivityEvaluation? evaluationAfterLock = null) : IActivityRepository
    {
        private bool groupLocked;

        public Task<Activity?> FindGroupActivityForLeaderAsync(Guid groupId, Guid activityId, Guid userId, CancellationToken token) =>
            Task.FromResult<Activity?>(activity);
        public Task<Activity?> FindGroupActivityForLeaderForUpdateAsync(Guid groupId, Guid activityId, Guid userId, CancellationToken token) =>
            Task.FromResult<Activity?>(lockedActivity ?? activity);
        public Task<ActivityEvaluation?> FindLatestEvaluationForActivityAsync(Guid activityId, CancellationToken token) =>
            Task.FromResult(groupLocked ? evaluationAfterLock : evaluationBeforeLock);
        public Task LockGroupAsync(Guid groupId, CancellationToken token)
        {
            groupLocked = true;
            return Task.CompletedTask;
        }
        public Task AddEvaluationAsync(Guid activityId, ActivityEvaluation evaluation, CancellationToken token) => Task.CompletedTask;
        public Task<int> CountActiveByOwnerAsync(Guid id, CancellationToken token) => Task.FromResult(0);
        public Task<int> CountActiveByGroupAsync(Guid id, CancellationToken token) => Task.FromResult(1);
        public Task AddAsync(Activity value, ActivityEvaluation evaluation, CancellationToken token) => Task.CompletedTask;
        public Task<Activity?> FindOwnedByIdAsync(Guid id, Guid activityId, CancellationToken token) => Task.FromResult<Activity?>(null);
        public Task<IReadOnlyList<Activity>> ListOwnedAsync(Guid id, ActivityStatus? status, ActivityCategory? category, CancellationToken token) =>
            Task.FromResult<IReadOnlyList<Activity>>([]);
        public Task<IReadOnlyList<Activity>> ListVisibleGroupActivitiesAsync(Guid id, Guid userId, CancellationToken token) =>
            Task.FromResult<IReadOnlyList<Activity>>([]);
        public Task<Activity?> FindGroupActivityForMemberAsync(Guid id, Guid activityId, Guid userId, CancellationToken token) =>
            Task.FromResult<Activity?>(null);
        public Task<IReadOnlyList<ActivityEvaluation>> ListEvaluationsAsync(Guid id, Guid activityId, CancellationToken token) =>
            Task.FromResult<IReadOnlyList<ActivityEvaluation>>([]);
        public Task<ActivityEvaluation?> FindLatestEvaluationAsync(Guid id, Guid activityId, CancellationToken token) =>
            Task.FromResult<ActivityEvaluation?>(null);
    }
}
