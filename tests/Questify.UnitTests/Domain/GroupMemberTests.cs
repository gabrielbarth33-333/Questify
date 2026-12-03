using Questify.Domain.Entities;
using Questify.Domain.Exceptions;
using Questify.Domain.Events;
using Questify.Domain.ValueObjects;
using Xunit;

namespace Questify.UnitTests.Domain;

public sealed class GroupMemberTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CreateLeader_SetsIdentityRoleAndJoinedAt()
    {
        var groupId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var member = GroupMember.CreateLeader(groupId, userId, FixedNow);

        Assert.Equal(groupId, member.GroupId);
        Assert.Equal(userId, member.UserId);
        Assert.Equal(GroupRole.Leader, member.Role);
        Assert.Equal(FixedNow.UtcDateTime, member.JoinedAt);
    }

    [Fact]
    public void CreateMember_SetsMemberRole()
    {
        var member = GroupMember.CreateMember(Guid.NewGuid(), Guid.NewGuid(), FixedNow);

        Assert.Equal(GroupRole.Member, member.Role);
    }

    [Fact]
    public void Create_RejectsEmptyIds()
    {
        Assert.Throws<ArgumentException>(() => GroupMember.CreateLeader(Guid.Empty, Guid.NewGuid(), FixedNow));
        Assert.Throws<ArgumentException>(() => GroupMember.CreateMember(Guid.NewGuid(), Guid.Empty, FixedNow));
    }

    [Fact]
    public void Leader_CannotBeRemoved()
    {
        var leader = GroupMember.CreateLeader(Guid.NewGuid(), Guid.NewGuid(), FixedNow);

        var exception = Assert.Throws<DomainException>(() => leader.Remove(FixedNow.AddHours(1)));

        Assert.Equal("leader_cannot_leave", exception.Code);
    }

    [Fact]
    public void Member_CanBeRemoved()
    {
        var member = GroupMember.CreateMember(Guid.NewGuid(), Guid.NewGuid(), FixedNow);

        member.Remove(FixedNow.AddHours(1));

        Assert.Equal(FixedNow.AddHours(1).UtcDateTime, member.RemovedAt);
    }

    [Fact]
    public void GroupMemberJoined_ContainsMembershipIdentityAndTimestamp()
    {
        var groupId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var joinedAt = FixedNow.UtcDateTime;

        var @event = new GroupMemberJoined(groupId, userId, joinedAt);

        Assert.Equal(groupId, @event.GroupId);
        Assert.Equal(userId, @event.UserId);
        Assert.Equal(joinedAt, @event.JoinedAt);
    }
}
