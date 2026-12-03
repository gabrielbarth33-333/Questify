using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.UseCases.Groups;
using Questify.Domain.Entities;
using Questify.Domain.ValueObjects;
using Xunit;

namespace Questify.UnitTests.Application;

public sealed class GroupUseCaseTests
{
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
    public async Task Removed_member_cannot_access_group()
    {
        var member = GroupMember.CreateMember(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow);
        member.Remove(DateTimeOffset.UtcNow);
        var sut = CreateAccessService(
            memberRepository: new FakeGroupMemberRepository { Member = member });

        var exception = await Assert.ThrowsAsync<ForbiddenException>(() =>
            sut.RequireMemberAsync(member.GroupId, CancellationToken.None));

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

    private static GroupAccessService CreateAccessService(
        ICurrentUser? currentUser = null,
        FakeGroupRepository? repository = null,
        FakeGroupMemberRepository? memberRepository = null) =>
        new(
            currentUser ?? new FakeCurrentUser(Guid.NewGuid()),
            repository ?? new FakeGroupRepository { VisibleGroup = CreateGroup() },
            memberRepository ?? new FakeGroupMemberRepository());

    private static Group CreateGroup() =>
        Group.Create("Grupo de teste", null, "UTC", DateTimeOffset.UtcNow);

    private sealed class FakeCurrentUser(Guid userId, bool isAuthenticated = true) : ICurrentUser
    {
        public Guid UserId { get; } = userId;

        public bool IsAuthenticated { get; } = isAuthenticated;
    }

    private sealed class FakeGroupRepository : IGroupRepository
    {
        public Group? VisibleGroup { get; init; }

        public Task<int> CountActiveOwnedGroupsAsync(
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult(0);

        public Task AddAsync(Group group, CancellationToken cancellationToken) =>
            Task.CompletedTask;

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
        public GroupMember? Member { get; init; }

        public Task<GroupMember?> FindMemberAsync(
            Guid groupId,
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult(Member);

        public Task<int> CountMembersAsync(Guid groupId, CancellationToken cancellationToken) =>
            Task.FromResult(0);

        public Task AddAsync(GroupMember member, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task RemoveAsync(GroupMember member, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }
}
