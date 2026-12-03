using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.Options;
using Questify.Application.UseCases.Groups;
using Questify.Domain.Entities;
using Questify.Domain.Events;
using Questify.Domain.ValueObjects;
using Xunit;

namespace Questify.UnitTests.Application;

public sealed class GroupUseCaseTests
{
    [Fact]
    public async Task Create_group_persists_group_and_leader_in_one_transaction()
    {
        var groups = new FakeGroupRepository();
        var members = new FakeGroupMemberRepository();
        var unitOfWork = new FakeUnitOfWork();
        var dispatcher = new FakeEventDispatcher();
        var sut = CreateCreateGroupUseCase(groups, members, unitOfWork, dispatcher);

        var result = await sut.ExecuteAsync(
            new CreateGroupCommand("Estudos", null, "UTC"),
            CancellationToken.None);

        Assert.Equal(1, unitOfWork.TransactionCallCount);
        Assert.Equal(1, groups.AddCallCount);
        Assert.Equal(1, members.AddCallCount);
        Assert.Equal("Estudos", result.Name);
        Assert.Single(dispatcher.Events);
    }

    [Fact]
    public async Task Create_group_rejects_the_group_limit()
    {
        var groups = new FakeGroupRepository { ActiveGroupCount = 3 };
        var unitOfWork = new FakeUnitOfWork();
        var sut = CreateCreateGroupUseCase(
            groups,
            unitOfWork: unitOfWork,
            limits: new GroupLimitsOptions { MaxGroupsPerUser = 3 });

        var action = () => sut.ExecuteAsync(
            new CreateGroupCommand("Estudos", null, "UTC"),
            CancellationToken.None);

        var exception = await Assert.ThrowsAsync<ConflictException>(action);
        Assert.Equal("group_limit_reached", exception.Code);
        Assert.Equal(1, unitOfWork.TransactionCallCount);
    }

    [Fact]
    public async Task Create_group_uses_configured_group_limit()
    {
        var groups = new FakeGroupRepository { ActiveGroupCount = 4 };
        var unitOfWork = new FakeUnitOfWork();
        var sut = CreateCreateGroupUseCase(
            groups,
            unitOfWork: unitOfWork,
            limits: new GroupLimitsOptions { MaxGroupsPerUser = 5 });

        var result = await sut.ExecuteAsync(
            new CreateGroupCommand("Estudos", null, "UTC"),
            CancellationToken.None);

        Assert.Equal("Estudos", result.Name);
        Assert.Equal(1, unitOfWork.TransactionCallCount);
    }

    [Fact]
    public void Group_limits_default_to_ten_and_reject_invalid_values()
    {
        var defaults = new GroupLimitsOptions();
        defaults.Validate();

        Assert.Equal(10, defaults.MaxGroupsPerUser);

        var invalid = new GroupLimitsOptions { MaxGroupsPerUser = 0 };
        Assert.Throws<InvalidOperationException>(invalid.Validate);
    }

    [Fact]
    public async Task Update_group_requires_leader_and_persists_changes()
    {
        var group = CreateGroup();
        var member = GroupMember.CreateLeader(group.Id, Guid.NewGuid(), DateTimeOffset.UtcNow);
        var groups = new FakeGroupRepository { VisibleGroup = group };
        var members = new FakeGroupMemberRepository { Member = member };
        var sut = CreateUpdateGroupUseCase(groups, members, member.UserId);

        var result = await sut.ExecuteAsync(
            group.Id,
            new UpdateGroupCommand("Novo nome", "Descrição", "UTC"),
            CancellationToken.None);

        Assert.Equal("Novo nome", result.Name);
        Assert.Equal(1, groups.UpdateCallCount);
    }

    [Fact]
    public async Task Archive_group_returns_not_found_when_already_archived()
    {
        var group = CreateGroup();
        group.Archive(DateTimeOffset.UtcNow);
        var sut = CreateArchiveGroupUseCase(
            new FakeGroupRepository { VisibleGroup = group },
            new FakeGroupMemberRepository());

        var exception = await Assert.ThrowsAsync<NotFoundException>(() =>
            sut.ExecuteAsync(group.Id, CancellationToken.None));

        Assert.Equal("not_found", exception.Code);
    }

    [Fact]
    public void Group_access_requires_authentication()
    {
        var currentUser = new FakeCurrentUser(Guid.NewGuid(), isAuthenticated: false);
        var sut = CreateAccessService(currentUser);

        var exception = Assert.Throws<UnauthorizedException>(
            () => sut.RequireAuthenticatedUser());

        Assert.Equal("unauthorized", exception.Code);
    }

    [Fact]
    public async Task Non_member_group_lookup_is_not_found()
    {
        var repository = new FakeGroupRepository { VisibleGroup = null };
        var sut = CreateAccessService(repository: repository);

        var exception = await Assert.ThrowsAsync<NotFoundException>(() =>
            sut.RequireVisibleGroupAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Equal("not_found", exception.Code);
    }

    [Fact]
    public async Task Archived_group_lookup_is_not_found()
    {
        var group = CreateGroup();
        group.Archive(DateTimeOffset.UtcNow);
        var repository = new FakeGroupRepository { VisibleGroup = group };
        var sut = CreateAccessService(repository: repository);

        var exception = await Assert.ThrowsAsync<NotFoundException>(() =>
            sut.RequireVisibleGroupAsync(group.Id, CancellationToken.None));

        Assert.Equal("not_found", exception.Code);
    }

    [Fact]
    public async Task Member_access_requires_membership()
    {
        var repository = new FakeGroupMemberRepository { Member = null };
        var sut = CreateAccessService(memberRepository: repository);

        var exception = await Assert.ThrowsAsync<ForbiddenException>(() =>
            sut.RequireMemberAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Equal("forbidden", exception.Code);
    }

    [Fact]
    public async Task Non_member_cannot_access_group()
    {
        var sut = CreateAccessService(
            memberRepository: new FakeGroupMemberRepository { Member = null });

        var exception = await Assert.ThrowsAsync<ForbiddenException>(() =>
            sut.RequireMemberAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Equal("forbidden", exception.Code);
    }

    [Fact]
    public async Task Leader_access_rejects_regular_member()
    {
        var member = GroupMember.CreateMember(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow);
        var sut = CreateAccessService(
            memberRepository: new FakeGroupMemberRepository { Member = member });

        var exception = await Assert.ThrowsAsync<ForbiddenException>(() =>
            sut.RequireLeaderAsync(member.GroupId, CancellationToken.None));

        Assert.Equal("forbidden", exception.Code);
    }

    [Fact]
    public async Task Leader_access_returns_leader_membership()
    {
        var userId = Guid.NewGuid();
        var member = GroupMember.CreateLeader(Guid.NewGuid(), userId, DateTimeOffset.UtcNow);
        var sut = CreateAccessService(
            currentUser: new FakeCurrentUser(userId),
            memberRepository: new FakeGroupMemberRepository { Member = member });

        var result = await sut.RequireLeaderAsync(member.GroupId, CancellationToken.None);

        Assert.Same(member, result);
    }

    [Theory]
    [InlineData("remove")]
    [InlineData("leave")]
    public async Task Leader_operations_are_rejected(string operation)
    {
        var userId = Guid.NewGuid();
        var group = CreateGroup();
        var members = new FakeGroupMemberRepository
        {
            Member = GroupMember.CreateLeader(group.Id, userId, DateTimeOffset.UtcNow)
        };
        var access = CreateAccessService(
            currentUser: new FakeCurrentUser(userId),
            repository: new FakeGroupRepository { VisibleGroup = group },
            memberRepository: members);
        var unitOfWork = new FakeUnitOfWork();
        var action = operation == "remove"
            ? new RemoveGroupMemberUseCase(access, members, unitOfWork)
                .ExecuteAsync(group.Id, userId, CancellationToken.None)
            : new LeaveGroupUseCase(access, members, unitOfWork)
                .ExecuteAsync(group.Id, CancellationToken.None);

        var exception = await Assert.ThrowsAsync<ConflictException>(() => action);

        Assert.Equal(
            operation == "remove" ? "cannot_remove_leader" : "leader_cannot_leave",
            exception.Code);
        Assert.Equal(0, unitOfWork.TransactionCallCount);
    }

    [Fact]
    public async Task Non_leader_cannot_remove_a_member()
    {
        var group = CreateGroup();
        var members = new FakeGroupMemberRepository
        {
            Member = GroupMember.CreateMember(group.Id, Guid.NewGuid(), DateTimeOffset.UtcNow)
        };
        var access = CreateAccessService(
            repository: new FakeGroupRepository { VisibleGroup = group },
            memberRepository: members);
        var unitOfWork = new FakeUnitOfWork();

        var exception = await Assert.ThrowsAsync<ForbiddenException>(() =>
            new RemoveGroupMemberUseCase(access, members, unitOfWork)
                .ExecuteAsync(group.Id, Guid.NewGuid(), CancellationToken.None));

        Assert.Equal("forbidden", exception.Code);
        Assert.Equal(0, unitOfWork.TransactionCallCount);
    }

    [Fact]
    public async Task Removing_member_only_updates_the_membership_inside_a_transaction()
    {
        var group = CreateGroup();
        var callerId = Guid.NewGuid();
        var target = GroupMember.CreateMember(group.Id, Guid.NewGuid(), DateTimeOffset.UtcNow);
        var members = new FakeGroupMemberRepository { Member = target };
        var access = CreateAccessService(
            currentUser: new FakeCurrentUser(callerId),
            repository: new FakeGroupRepository { VisibleGroup = group },
            memberRepository: new LeaderThenTargetRepository(callerId, target));
        var unitOfWork = new FakeUnitOfWork();

        await new RemoveGroupMemberUseCase(access, members, unitOfWork)
            .ExecuteAsync(group.Id, target.UserId, CancellationToken.None);

        Assert.Equal(1, unitOfWork.TransactionCallCount);
        Assert.Equal(1, members.RemoveCallCount);
    }

    private static GroupAccessService CreateAccessService(
        ICurrentUser? currentUser = null,
        FakeGroupRepository? repository = null,
        IGroupMemberRepository? memberRepository = null) =>
        new(
            currentUser ?? new FakeCurrentUser(Guid.NewGuid()),
            repository ?? new FakeGroupRepository { VisibleGroup = CreateGroup() },
            memberRepository ?? new FakeGroupMemberRepository());

    private static CreateGroupUseCase CreateCreateGroupUseCase(
        FakeGroupRepository groups,
        FakeGroupMemberRepository? members = null,
        FakeUnitOfWork? unitOfWork = null,
        FakeEventDispatcher? dispatcher = null,
        Guid? userId = null,
        GroupLimitsOptions? limits = null) =>
        new(
            new FakeCurrentUser(userId ?? Guid.NewGuid()),
            groups,
            members ?? new FakeGroupMemberRepository(),
            unitOfWork ?? new FakeUnitOfWork(),
            new GroupCreationServices(
                new FakeUserRepository(),
                dispatcher ?? new FakeEventDispatcher(),
                new GroupCreationSettings(
                    new FixedTimeProvider(DateTimeOffset.UtcNow),
                    limits ?? new GroupLimitsOptions())));

    private static UpdateGroupUseCase CreateUpdateGroupUseCase(
        FakeGroupRepository groups,
        FakeGroupMemberRepository members,
        Guid userId) =>
        new(
            new GroupAccessService(new FakeCurrentUser(userId), groups, members),
            groups,
            members,
            new FakeUnitOfWork(),
            new FixedTimeProvider(DateTimeOffset.UtcNow));

    private static ArchiveGroupUseCase CreateArchiveGroupUseCase(
        FakeGroupRepository groups,
        FakeGroupMemberRepository members) =>
        new(
            new GroupAccessService(new FakeCurrentUser(Guid.NewGuid()), groups, members),
            groups,
            members,
            new FakeUnitOfWork(),
            new FixedTimeProvider(DateTimeOffset.UtcNow));

    private static Group CreateGroup() =>
        Group.Create("Grupo de teste", null, "UTC", DateTimeOffset.UtcNow);

    private sealed class FakeCurrentUser(Guid userId, bool isAuthenticated = true) : ICurrentUser
    {
        public Guid UserId { get; } = userId;

        public bool IsAuthenticated { get; } = isAuthenticated;
    }

    private sealed class FakeGroupRepository : IGroupRepository
    {
        public Group? VisibleGroup { get; set; }

        public int ActiveGroupCount { get; init; }

        public int AddCallCount { get; private set; }

        public int UpdateCallCount { get; private set; }

        public Task<int> CountActiveMembershipsAsync(
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult(ActiveGroupCount);

        public Task AddAsync(Group group, CancellationToken cancellationToken)
        {
            AddCallCount++;
            VisibleGroup = group;
            return Task.CompletedTask;
        }

        public Task UpdateAsync(Group group, CancellationToken cancellationToken)
        {
            UpdateCallCount++;
            return Task.CompletedTask;
        }

        public Task<Group?> FindActiveByIdAsync(
            Guid groupId,
            CancellationToken cancellationToken) =>
            Task.FromResult(VisibleGroup?.ArchivedAt is null ? VisibleGroup : null);

        public Task<Group?> FindVisibleToUserAsync(
            Guid groupId,
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult(VisibleGroup);

        public Task<IReadOnlyList<GroupResponse>> ListVisibleAsync(
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<GroupResponse>>([]);
    }

    private sealed class FakeGroupMemberRepository : IGroupMemberRepository
    {
        public GroupMember? Member { get; set; }

        public int AddCallCount { get; private set; }

        public int RemoveCallCount { get; private set; }

        public Task<IReadOnlyList<GroupMemberResponse>> ListMembersAsync(
            Guid groupId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<GroupMemberResponse>>([]);

        public Task<GroupMember?> FindMemberAsync(
            Guid groupId,
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult(Member);

        public Task<int> CountMembersAsync(Guid groupId, CancellationToken cancellationToken) =>
            Task.FromResult(0);

        public Task LockGroupAsync(Guid groupId, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task AddAsync(GroupMember member, CancellationToken cancellationToken)
        {
            AddCallCount++;
            Member = member;
            return Task.CompletedTask;
        }

        public Task RemoveAsync(GroupMember member, CancellationToken cancellationToken)
        {
            RemoveCallCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class LeaderThenTargetRepository(Guid leaderId, GroupMember target)
        : IGroupMemberRepository
    {
        private readonly GroupMember leader =
            GroupMember.CreateLeader(target.GroupId, leaderId, DateTimeOffset.UtcNow);

        public Task<IReadOnlyList<GroupMemberResponse>> ListMembersAsync(
            Guid groupId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<GroupMemberResponse>>([]);

        public Task<GroupMember?> FindMemberAsync(
            Guid groupId,
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult<GroupMember?>(userId == leaderId ? leader : target);

        public Task<int> CountMembersAsync(Guid groupId, CancellationToken cancellationToken) =>
            Task.FromResult(0);

        public Task LockGroupAsync(Guid groupId, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task AddAsync(GroupMember member, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task RemoveAsync(GroupMember member, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private sealed class FakeUserRepository : Questify.Domain.Interfaces.IUserRepository
    {
        public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken) => Task.FromResult(false);
        public Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken) => Task.FromResult(false);
        public Task<User?> FindByLoginAsync(string emailOrUsername, CancellationToken cancellationToken) => Task.FromResult<User?>(null);
        public Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken) => Task.FromResult<User?>(new UserStub(userId).Value);
        public Task<UserProgress?> FindProgressByUserIdAsync(Guid userId, CancellationToken cancellationToken) => Task.FromResult<UserProgress?>(null);
        public Task AddAsync(User user, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task AddProgressAsync(UserProgress progress, CancellationToken cancellationToken) => Task.CompletedTask;
        public Questify.Domain.Interfaces.UserRegistrationConflict? ClassifyRegistrationConflict(Exception exception) => null;
    }

    private sealed class UserStub
    {
        public UserStub(Guid id) => Value = User.Create("user@example.com", "user", "User", "hash", "UTC", DateTimeOffset.UtcNow);
        public User Value { get; }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int TransactionCallCount { get; private set; }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
        public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken = default)
        {
            TransactionCallCount++;
            await action(cancellationToken);
        }
    }

    private sealed class FakeEventDispatcher : IEventDispatcher
    {
        public List<GroupMemberJoined> Events { get; } = [];
        public Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken cancellationToken)
        {
            if (domainEvent is GroupMemberJoined joined)
            {
                Events.Add(joined);
            }

            return Task.CompletedTask;
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
