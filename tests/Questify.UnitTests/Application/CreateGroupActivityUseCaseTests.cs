using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.Options;
using Questify.Application.Services;
using Questify.Application.UseCases.Groups;
using Questify.Application.Validators;
using Questify.Domain.Entities;
using Questify.Domain.ValueObjects;
using Xunit;
using EvaluationResult = Questify.Application.DTOs.ActivityEvaluationResult;

namespace Questify.UnitTests.Application;

public sealed class CreateGroupActivityUseCaseTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 2, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Create_AsLeader_UsesGroupDraftAndPersistsEvaluation()
    {
        var group = Group.Create("Grupo", null, "UTC", Now);
        var userId = Guid.NewGuid();
        var repository = new FakeActivityRepository();
        var sut = CreateSut(group, userId, GroupRole.Leader, repository);

        var response = await sut.ExecuteAsync(group.Id, ValidCommand(), CancellationToken.None);

        Assert.Equal("Group", response.Scope);
        Assert.Equal(group.Id, response.GroupId);
        Assert.Equal(1, repository.AddCalls);
        Assert.Equal(group.Id, repository.AddedActivity!.GroupId);
        Assert.Null(repository.AddedActivity.OwnerUserId);
    }

    [Fact]
    public async Task Create_AsMember_ThrowsForbidden()
    {
        var group = Group.Create("Grupo", null, "UTC", Now);
        var sut = CreateSut(group, Guid.NewGuid(), GroupRole.Member, new FakeActivityRepository());

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            sut.ExecuteAsync(group.Id, ValidCommand(), CancellationToken.None));
    }

    [Fact]
    public async Task Create_WhenLeadershipChangesAfterLock_ThrowsForbiddenWithoutPersisting()
    {
        var group = Group.Create("Grupo", null, "UTC", Now);
        var userId = Guid.NewGuid();
        var repository = new FakeActivityRepository();
        var memberRepository = new SequencedGroupMemberRepository(
            GroupMember.CreateLeader(group.Id, userId, Now),
            GroupMember.CreateMember(group.Id, userId, Now));
        var sut = CreateSut(group, userId, repository, memberRepository);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            sut.ExecuteAsync(group.Id, ValidCommand(), CancellationToken.None));

        Assert.Equal(0, repository.AddCalls);
    }

    private static CreateGroupActivityUseCase CreateSut(
        Group group,
        Guid userId,
        GroupRole role,
        FakeActivityRepository repository) =>
        CreateSut(
            group,
            userId,
            repository,
            new SequencedGroupMemberRepository(
                role == GroupRole.Leader
                    ? GroupMember.CreateLeader(group.Id, userId, Now)
                    : GroupMember.CreateMember(group.Id, userId, Now)));

    private static CreateGroupActivityUseCase CreateSut(
        Group group,
        Guid userId,
        FakeActivityRepository repository,
        IGroupMemberRepository memberRepository) =>
        new(
            repository,
            new ActivityEvaluationService(
                new FakeEvaluator(new EvaluationResult(
                    3, 3, "Valid.", 1m, "Fake", "fake", "v1")),
                new ActivityEvaluationResultValidator()),
            new FakeUnitOfWork(),
            new GroupActivityAccessService(
                new FakeGroupRepository(group),
                memberRepository),
            new GroupActivityCreationContext(
                new FakeCurrentUser(userId),
                new FixedTimeProvider(Now),
                new GroupLimitsOptions()));

    private static CreateActivityCommand ValidCommand() =>
        new("Estudar C#", "Descrição", ActivityCategory.Studies, 30, 3, 3,
            new ActivityRecurrenceInput(RecurrenceType.None, new DateOnly(2027, 1, 2), null, null, null));

    private sealed class FakeEvaluator(EvaluationResult result) : IActivityEvaluator
    {
        public Task<EvaluationResult> EvaluateAsync(
            ActivityEvaluationRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(result);
    }

    private sealed class FakeActivityRepository : IActivityRepository
    {
        public int AddCalls { get; private set; }
        public Activity? AddedActivity { get; private set; }

        public Task<int> CountActiveByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken) =>
            Task.FromResult(0);
        public Task<int> CountActiveByGroupAsync(Guid groupId, CancellationToken cancellationToken) =>
            Task.FromResult(0);
        public Task AddAsync(Activity activity, ActivityEvaluation evaluation, CancellationToken cancellationToken)
        {
            AddCalls++;
            AddedActivity = activity;
            return Task.CompletedTask;
        }
        public Task<Activity?> FindOwnedByIdAsync(Guid ownerUserId, Guid activityId, CancellationToken cancellationToken) =>
            Task.FromResult<Activity?>(null);
        public Task<IReadOnlyList<Activity>> ListVisibleGroupActivitiesAsync(Guid groupId, Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Activity>>([]);
        public Task LockGroupAsync(Guid groupId, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<IReadOnlyList<Activity>> ListOwnedAsync(Guid ownerUserId, ActivityStatus? status, ActivityCategory? category, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Activity>>([]);
        public Task<Activity?> FindGroupActivityForMemberAsync(Guid groupId, Guid activityId, Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult<Activity?>(null);
        public Task<Activity?> FindGroupActivityForLeaderAsync(Guid groupId, Guid activityId, Guid leaderUserId, CancellationToken cancellationToken) =>
            Task.FromResult<Activity?>(null);
        public Task<IReadOnlyList<ActivityEvaluation>> ListEvaluationsAsync(Guid ownerUserId, Guid activityId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ActivityEvaluation>>([]);
        public Task<ActivityEvaluation?> FindLatestEvaluationAsync(Guid ownerUserId, Guid activityId, CancellationToken cancellationToken) =>
            Task.FromResult<ActivityEvaluation?>(null);
        public Task AddEvaluationAsync(Guid activityId, ActivityEvaluation evaluation, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private sealed class FakeGroupRepository(Group group) : IGroupRepository
    {
        public Task<Group?> FindActiveByIdAsync(Guid groupId, CancellationToken cancellationToken) =>
            Task.FromResult<Group?>(groupId == group.Id ? group : null);
        public Task<int> CountActiveMembershipsAsync(Guid userId, CancellationToken cancellationToken) => Task.FromResult(0);
        public Task AddAsync(Group group, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task UpdateAsync(Group group, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<Group?> FindVisibleToUserAsync(Guid groupId, Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult<Group?>(groupId == group.Id ? group : null);
        public Task<IReadOnlyList<GroupResponse>> ListVisibleAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<GroupResponse>>([]);
    }

    private sealed class SequencedGroupMemberRepository(params GroupMember?[] members) : IGroupMemberRepository
    {
        private int callCount;

        public Task<GroupMember?> FindMemberAsync(Guid groupId, Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult(
                members[Math.Min(callCount++, members.Length - 1)] is { } member
                && member.GroupId == groupId
                && member.UserId == userId
                    ? member
                    : null);
        public Task<IReadOnlyList<GroupMemberResponse>> ListMembersAsync(Guid groupId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<GroupMemberResponse>>([]);
        public Task<int> CountMembersAsync(Guid groupId, CancellationToken cancellationToken) => Task.FromResult(0);
        public Task LockGroupAsync(Guid groupId, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task AddAsync(GroupMember member, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task RemoveAsync(GroupMember member, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
        public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken = default) =>
            await action(cancellationToken);
    }

    private sealed class FakeCurrentUser(Guid userId) : ICurrentUser
    {
        public Guid UserId => userId;
        public bool IsAuthenticated => true;
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
