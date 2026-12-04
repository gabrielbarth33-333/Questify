using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.UseCases.Groups;
using Questify.Domain.Entities;
using Questify.Domain.ValueObjects;
using Xunit;

namespace Questify.UnitTests.Application;

public sealed class GroupActivityAccessTests
{
    [Theory]
    [InlineData(true, true, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public async Task AccessService_ResolvesGroupActivityPermissions(
        bool isLeader,
        bool isMember,
        bool expectsNotFound)
    {
        var groupId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var group = Group.Create("Grupo", null, "UTC", DateTimeOffset.UtcNow);
        groupId = group.Id;
        var groups = new FakeGroupRepository(group);
        var members = new FakeGroupMemberRepository(
            isMember
                ? (isLeader
                    ? GroupMember.CreateLeader(groupId, userId, DateTimeOffset.UtcNow)
                    : GroupMember.CreateMember(groupId, userId, DateTimeOffset.UtcNow))
                : null);
        var service = new GroupActivityAccessService(groups, members);

        if (expectsNotFound)
        {
            await Assert.ThrowsAsync<NotFoundException>(() =>
                service.ResolveAsync(groupId, userId, requireLeader: false));
            return;
        }

        var access = await service.ResolveAsync(
            groupId,
            userId,
            requireLeader: isLeader);

        Assert.True(access.IsMember);
        Assert.Equal(isLeader, access.IsLeader);
        Assert.True(access.CanView);
        Assert.Equal(isLeader, access.CanManage);
    }

    [Fact]
    public async Task AccessService_RejectsMemberForLeaderOperationAfterVisibilityCheck()
    {
        var groupId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var group = Group.Create("Grupo", null, "UTC", DateTimeOffset.UtcNow);
        groupId = group.Id;
        var groups = new FakeGroupRepository(group);
        var members = new FakeGroupMemberRepository(
            GroupMember.CreateMember(groupId, userId, DateTimeOffset.UtcNow));
        var service = new GroupActivityAccessService(groups, members);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.ResolveAsync(
                groupId,
                userId,
                requireLeader: true));
    }

    private sealed class FakeGroupRepository(Group group) : IGroupRepository
    {
        public Task<int> CountActiveMembershipsAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult(0);

        public Task AddAsync(Group group, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task UpdateAsync(Group group, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<Group?> FindActiveByIdAsync(Guid groupId, CancellationToken cancellationToken) =>
            Task.FromResult<Group?>(groupId == group.Id ? group : null);

        public Task<Group?> FindVisibleToUserAsync(
            Guid groupId,
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult<Group?>(groupId == group.Id ? group : null);

        public Task<IReadOnlyList<GroupResponse>> ListVisibleAsync(
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<GroupResponse>>([]);
    }

    private sealed class FakeGroupMemberRepository(GroupMember? member) : IGroupMemberRepository
    {
        public Task<IReadOnlyList<GroupMemberResponse>> ListMembersAsync(
            Guid groupId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<GroupMemberResponse>>([]);

        public Task<GroupMember?> FindMemberAsync(
            Guid groupId,
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult(member is not null && member.GroupId == groupId && member.UserId == userId
                ? member
                : null);

        public Task<int> CountMembersAsync(Guid groupId, CancellationToken cancellationToken) =>
            Task.FromResult(0);

        public Task LockGroupAsync(Guid groupId, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task AddAsync(GroupMember member, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task RemoveAsync(GroupMember member, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
