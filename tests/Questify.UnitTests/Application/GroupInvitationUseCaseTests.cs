using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.Options;
using Questify.Application.UseCases.Groups;
using Questify.Domain.Entities;
using Questify.Domain.Events;
using Questify.Domain.Interfaces;
using Questify.Domain.ValueObjects;
using Xunit;

namespace Questify.UnitTests.Application;

public sealed class GroupInvitationUseCaseTests
{
    private static readonly DateTimeOffset Now =
        new(2030, 12, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Send_requires_authentication()
    {
        var context = CreateContext(authenticated: false);

        var exception = await Assert.ThrowsAsync<UnauthorizedException>(() =>
            context.Sut.ExecuteAsync(
                new SendGroupInvitationCommand(context.GroupId, "target"),
                CancellationToken.None));

        Assert.Equal("unauthorized", exception.Code);
    }

    [Fact]
    public async Task Send_rejects_regular_member()
    {
        var context = CreateContext(leader: false);

        var exception = await Assert.ThrowsAsync<ForbiddenException>(() =>
            context.Sut.ExecuteAsync(
                new SendGroupInvitationCommand(context.GroupId, "target"),
                CancellationToken.None));

        Assert.Equal("forbidden", exception.Code);
    }

    [Fact]
    public async Task Send_rejects_missing_user()
    {
        var context = CreateContext(targetExists: false);

        var exception = await Assert.ThrowsAsync<NotFoundException>(() =>
            context.Sut.ExecuteAsync(
                new SendGroupInvitationCommand(context.GroupId, "missing"),
                CancellationToken.None));

        Assert.Equal("not_found", exception.Code);
    }

    [Theory]
    [InlineData("already_member")]
    [InlineData("invitation_already_pending")]
    [InlineData("group_full")]
    public async Task Send_rejects_domain_conflicts(string code)
    {
        var context = CreateContext();
        if (code == "already_member")
        {
            context.Members.TargetMember = GroupMember.CreateMember(
                context.GroupId, context.Target!.Id, Now);
        }
        else if (code == "invitation_already_pending")
        {
            context.Invitations.Pending = GroupInvitation.Create(
                context.GroupId, context.Target!.Id, context.LeaderId, Now);
        }
        else
        {
            context.Members.MemberCount = 30;
        }

        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            context.Sut.ExecuteAsync(
                new SendGroupInvitationCommand(context.GroupId, "target"),
                CancellationToken.None));

        Assert.Equal(code, exception.Code);
    }

    [Fact]
    public async Task Send_replaces_expired_invitation_without_a_cleanup_job()
    {
        var context = CreateContext();
        var expired = GroupInvitation.Create(
            context.GroupId, context.Target!.Id, context.LeaderId, Now.AddDays(-8));
        context.Invitations.Pending = expired;

        await context.Sut.ExecuteAsync(
            new SendGroupInvitationCommand(context.GroupId, "target"),
            CancellationToken.None);

        Assert.Equal(InvitationStatus.Cancelled, expired.Status);
        Assert.Single(context.Invitations.Added);
        Assert.Equal(InvitationStatus.Pending, context.Invitations.Added[0].Status);
        Assert.Equal(1, context.Members.LockCallCount);
    }

    [Fact]
    public async Task Decline_rejects_expired_invitation()
    {
        var context = CreateContext();
        context.Invitations.Pending = GroupInvitation.Create(
            context.GroupId, context.CurrentUserId, context.LeaderId, Now.AddDays(-8));

        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            context.Decline.ExecuteAsync(context.Invitations.Pending.Id, CancellationToken.None));

        Assert.Equal("invitation_expired", exception.Code);
    }

    [Fact]
    public async Task Accept_adds_member_and_marks_invitation_accepted_in_one_transaction()
    {
        var invitation = GroupInvitation.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Now);
        var context = CreateAcceptContext(invitation);

        var result = await context.Sut.ExecuteAsync(invitation.Id, CancellationToken.None);

        Assert.Equal(InvitationStatus.Accepted, result.Status);
        Assert.Equal(1, context.UnitOfWork.TransactionCallCount);
        Assert.Single(context.Members.Added);
        Assert.Equal(invitation.InvitedUserId, context.Dispatcher.PublishedEvent!.UserId);
        Assert.Equal(InvitationStatus.Accepted, invitation.Status);
    }

    [Fact]
    public async Task Accept_expired_invitation_returns_expired_conflict_without_event()
    {
        var clock = new FixedTimeProvider(Now);
        var invitation = GroupInvitation.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Now.AddDays(-8));
        var context = CreateAcceptContext(invitation, clock);

        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            context.Sut.ExecuteAsync(invitation.Id, CancellationToken.None));

        Assert.Equal("invitation_expired", exception.Code);
        Assert.Empty(context.Dispatcher.Events);
        Assert.Empty(context.Members.Added);
    }

    [Theory]
    [InlineData("group_limit_reached", 10, 1)]
    [InlineData("group_full", 0, 30)]
    public async Task Accept_rejects_limits_without_event(
        string code,
        int userGroupCount,
        int memberCount)
    {
        var invitation = GroupInvitation.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Now);
        var context = CreateAcceptContext(
            invitation,
            userGroupCount: userGroupCount,
            memberCount: memberCount);

        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            context.Sut.ExecuteAsync(invitation.Id, CancellationToken.None));

        Assert.Equal(code, exception.Code);
        Assert.Empty(context.Dispatcher.Events);
    }

    [Fact]
    public async Task Cancel_changes_pending_invitation_to_cancelled()
    {
        var context = CreateContext();
        context.Invitations.Pending = GroupInvitation.Create(
            context.GroupId, context.Target!.Id, context.LeaderId, Now);

        await context.Cancel.ExecuteAsync(
            context.GroupId,
            context.Invitations.Pending.Id,
            CancellationToken.None);

        Assert.Equal(InvitationStatus.Cancelled, context.Invitations.Pending.Status);
    }

    [Fact]
    public async Task List_sent_requires_leader_and_returns_repository_projection()
    {
        var context = CreateContext();
        var expected = InvitationResponse(context.GroupId, context.Target!.Id, "target");
        context.Invitations.Sent = [expected];

        var result = await context.ListSent.ExecuteAsync(
            context.GroupId,
            CancellationToken.None);

        Assert.Equal([expected], result);
        Assert.Equal(context.GroupId, context.Invitations.ListedSentGroupId);
    }

    [Fact]
    public async Task List_sent_rejects_regular_member()
    {
        var context = CreateContext(leader: false);

        var exception = await Assert.ThrowsAsync<ForbiddenException>(() =>
            context.ListSent.ExecuteAsync(context.GroupId, CancellationToken.None));

        Assert.Equal("forbidden", exception.Code);
    }

    [Fact]
    public async Task List_received_requires_authentication_and_is_isolated_to_current_user()
    {
        var context = CreateContext();
        var expected = InvitationResponse(context.GroupId, context.CurrentUserId, "current");
        context.Invitations.Received = [expected];

        var result = await context.ListReceived.ExecuteAsync(CancellationToken.None);

        Assert.Equal([expected], result);
        Assert.Equal(context.CurrentUserId, context.Invitations.ListedReceivedUserId);
        Assert.Equal(Now.UtcDateTime, context.Invitations.ListedReceivedAt);

        var unauthenticated = CreateContext(authenticated: false);
        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            unauthenticated.ListReceived.ExecuteAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Cancel_rejects_invitation_from_another_group()
    {
        var context = CreateContext();
        context.Invitations.Pending = GroupInvitation.Create(
            Guid.NewGuid(), context.Target!.Id, context.LeaderId, Now);

        var exception = await Assert.ThrowsAsync<NotFoundException>(() =>
            context.Cancel.ExecuteAsync(
                context.GroupId,
                context.Invitations.Pending.Id,
                CancellationToken.None));

        Assert.Equal("not_found", exception.Code);
    }

    [Fact]
    public async Task Decline_rejects_invitation_for_another_user()
    {
        var context = CreateContext();
        context.Invitations.Pending = GroupInvitation.Create(
            context.GroupId, Guid.NewGuid(), context.LeaderId, Now);

        var exception = await Assert.ThrowsAsync<NotFoundException>(() =>
            context.Decline.ExecuteAsync(
                context.Invitations.Pending.Id,
                CancellationToken.None));

        Assert.Equal("not_found", exception.Code);
    }

    private static GroupInvitationResponse InvitationResponse(
        Guid groupId,
        Guid invitedUserId,
        string username) =>
        new(
            Guid.NewGuid(),
            groupId,
            "Group",
            invitedUserId,
            username,
            InvitationStatus.Pending,
            Now.UtcDateTime,
            Now.UtcDateTime.AddDays(7),
            null);

    private static Context CreateContext(
        bool authenticated = true,
        bool leader = true,
        User? target = null,
        bool targetExists = true)
    {
        var group = Group.Create("Group", null, "UTC", Now);
        var groupId = group.Id;
        var leaderId = Guid.NewGuid();
        var currentUserId = leader ? leaderId : Guid.NewGuid();
        if (targetExists)
        {
            target ??= User.Create(
                "target@example.com",
                "target",
                "Target",
                "hash",
                "UTC",
                Now);
        }
        var members = new FakeMembers
        {
            Leader = GroupMember.CreateLeader(groupId, leaderId, Now),
            TargetMember = null
        };
        var invitations = new FakeInvitations();
        var users = new FakeUsers { Target = targetExists ? target : null };
        var groups = new FakeGroups { Group = group };
        var access = new GroupAccessService(
            new FakeCurrentUser(currentUserId, authenticated),
            groups,
            members);
        var time = new FixedTimeProvider(Now);
        var services = new GroupInvitationServices(users, time, new GroupLimitsOptions());
        var unitOfWork = new FakeUnitOfWork();
        return new Context(
            groupId,
            leaderId,
            currentUserId,
            target,
            members,
            invitations,
            new SendGroupInvitationUseCase(access, invitations, members, unitOfWork, services),
            new CancelGroupInvitationUseCase(
                access, invitations, unitOfWork, time,
                new GroupInvitationMutationServices(groups, members)),
            new DeclineGroupInvitationUseCase(
                access, invitations, unitOfWork, time,
                new GroupInvitationMutationServices(groups, members)),
            new ListSentInvitationsUseCase(access, invitations),
            new ListReceivedInvitationsUseCase(access, invitations, time));
    }

    private static AcceptContext CreateAcceptContext(
        GroupInvitation invitation,
        TimeProvider? clock = null,
        int userGroupCount = 0,
        int memberCount = 1)
    {
        var invitations = new FakeInvitations { Pending = invitation };
        var members = new FakeMembers { MemberCount = memberCount };
        var groups = new FakeGroups
        {
            Group = Group.Create("Test", null, "UTC", Now),
            ActiveGroupCount = userGroupCount
        };
        var unitOfWork = new FakeUnitOfWork();
        var dispatcher = new FakeEventDispatcher();
        var sut = new AcceptGroupInvitationUseCase(
            new FakeCurrentUser(invitation.InvitedUserId, authenticated: true),
            invitations,
            members,
            unitOfWork,
            new GroupAcceptanceServices(
                groups,
                dispatcher,
                clock ?? new FixedTimeProvider(Now),
                new GroupLimitsOptions()));
        return new AcceptContext(sut, unitOfWork, members, dispatcher);
    }

    private sealed record Context(
        Guid GroupId,
        Guid LeaderId,
        Guid CurrentUserId,
        User? Target,
        FakeMembers Members,
        FakeInvitations Invitations,
        SendGroupInvitationUseCase Sut,
        CancelGroupInvitationUseCase Cancel,
        DeclineGroupInvitationUseCase Decline,
        ListSentInvitationsUseCase ListSent,
        ListReceivedInvitationsUseCase ListReceived);

    private sealed record AcceptContext(
        AcceptGroupInvitationUseCase Sut,
        FakeUnitOfWork UnitOfWork,
        FakeMembers Members,
        FakeEventDispatcher Dispatcher);

    private sealed class FakeCurrentUser(Guid userId, bool authenticated) : ICurrentUser
    {
        public Guid UserId { get; } = userId;
        public bool IsAuthenticated { get; } = authenticated;
    }

    private sealed class FakeGroups : IGroupRepository
    {
        public Group? Group { get; init; }
        public int ActiveGroupCount { get; init; }
        public Task<int> CountActiveMembershipsAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult(ActiveGroupCount);
        public Task AddAsync(Group group, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task UpdateAsync(Group group, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<Group?> FindActiveByIdAsync(Guid groupId, CancellationToken cancellationToken) =>
            Task.FromResult(Group?.ArchivedAt is null ? Group : null);
        public Task<Group?> FindVisibleToUserAsync(Guid groupId, Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult(Group);
        public Task<IReadOnlyList<GroupResponse>> ListVisibleAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<GroupResponse>>([]);
    }

    private sealed class FakeMembers : IGroupMemberRepository
    {
        public GroupMember? Leader { get; init; }
        public GroupMember? TargetMember { get; set; }
        public int MemberCount { get; set; } = 1;
        public int LockCallCount { get; private set; }
        public List<GroupMember> Added { get; } = [];
        public Task<IReadOnlyList<GroupMemberResponse>> ListMembersAsync(Guid groupId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<GroupMemberResponse>>([]);
        public Task<GroupMember?> FindMemberAsync(Guid groupId, Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult<GroupMember?>(userId == Leader?.UserId ? Leader : TargetMember);
        public Task<int> CountMembersAsync(Guid groupId, CancellationToken cancellationToken) =>
            Task.FromResult(MemberCount);
        public Task LockGroupAsync(Guid groupId, CancellationToken cancellationToken)
        {
            LockCallCount++;
            return Task.CompletedTask;
        }
        public Task AddAsync(GroupMember member, CancellationToken cancellationToken)
        {
            Added.Add(member);
            return Task.CompletedTask;
        }
        public Task RemoveAsync(GroupMember member, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class FakeInvitations : IGroupInvitationRepository
    {
        public GroupInvitation? Pending { get; set; }
        public List<GroupInvitation> Added { get; } = [];
        public IReadOnlyList<GroupInvitationResponse> Sent { get; set; } = [];
        public IReadOnlyList<GroupInvitationResponse> Received { get; set; } = [];
        public Guid ListedSentGroupId { get; private set; }
        public Guid ListedReceivedUserId { get; private set; }
        public DateTime ListedReceivedAt { get; private set; }
        public Task AddAsync(GroupInvitation invitation, CancellationToken cancellationToken)
        {
            Added.Add(invitation);
            Pending = invitation;
            return Task.CompletedTask;
        }
        public Task UpdateAsync(GroupInvitation invitation, CancellationToken cancellationToken) =>
            Task.CompletedTask;
        public Task<IReadOnlyList<GroupInvitationResponse>> ListSentAsync(Guid groupId, CancellationToken cancellationToken)
        {
            ListedSentGroupId = groupId;
            return Task.FromResult(Sent);
        }
        public Task<IReadOnlyList<GroupInvitationResponse>> ListReceivedAsync(Guid userId, DateTime now, CancellationToken cancellationToken)
        {
            ListedReceivedUserId = userId;
            ListedReceivedAt = now;
            return Task.FromResult(Received);
        }
        public Task<GroupInvitation?> FindPendingForUpdateAsync(Guid invitationId, Guid invitedUserId, CancellationToken cancellationToken) =>
            Task.FromResult(Pending is { Id: var id } invitation && id == invitationId && invitation.InvitedUserId == invitedUserId ? Pending : null);
        public Task<Guid?> FindGroupIdAsync(Guid invitationId, CancellationToken cancellationToken) =>
            Task.FromResult<Guid?>(Pending is { Id: var id } invitation && id == invitationId ? invitation.GroupId : null);
        public Task<GroupInvitation?> FindPendingForGroupForUpdateAsync(Guid invitationId, Guid groupId, CancellationToken cancellationToken) =>
            Task.FromResult(Pending is { Id: var id } invitation && id == invitationId && invitation.GroupId == groupId ? Pending : null);
        public Task<GroupInvitation?> FindPendingForGroupAndUserForUpdateAsync(Guid groupId, Guid invitedUserId, CancellationToken cancellationToken) =>
            Task.FromResult(Pending is { } invitation && invitation.GroupId == groupId && invitation.InvitedUserId == invitedUserId && invitation.Status == InvitationStatus.Pending ? Pending : null);
        public Task<bool> ExistsPendingAsync(Guid groupId, Guid invitedUserId, DateTimeOffset now, CancellationToken cancellationToken) =>
            Task.FromResult(Pending is { } invitation && invitation.GroupId == groupId && invitation.InvitedUserId == invitedUserId && invitation.Status == InvitationStatus.Pending && invitation.ExpiresAt > now.UtcDateTime);
    }

    private sealed class FakeUsers : IUserRepository
    {
        public User? Target { get; init; }
        public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken) => Task.FromResult(false);
        public Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken) => Task.FromResult(false);
        public Task<User?> FindByLoginAsync(string emailOrUsername, CancellationToken cancellationToken) => Task.FromResult(Target);
        public Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken) => Task.FromResult<User?>(null);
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

    private sealed class FakeEventDispatcher : IEventDispatcher
    {
        public List<GroupMemberJoined> Events { get; } = [];
        public GroupMemberJoined? PublishedEvent => Events.LastOrDefault();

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
