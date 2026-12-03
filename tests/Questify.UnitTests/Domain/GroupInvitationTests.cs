using Questify.Domain.Entities;
using Questify.Domain.Exceptions;
using Questify.Domain.ValueObjects;
using Xunit;

namespace Questify.UnitTests.Domain;

public sealed class GroupInvitationTests
{
    private static readonly DateTimeOffset Created = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_StartsPendingAndExpiresAfterSevenDays()
    {
        var invitation = GroupInvitation.Create(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Created);

        Assert.Equal(InvitationStatus.Pending, invitation.Status);
        Assert.Equal(Created.UtcDateTime, invitation.CreatedAt);
        Assert.Equal(Created.UtcDateTime.AddDays(7), invitation.ExpiresAt);
        Assert.Null(invitation.RespondedAt);
        Assert.False(invitation.IsExpired(Created.AddDays(7).AddTicks(-1)));
        Assert.True(invitation.IsExpired(Created.AddDays(7)));
    }

    [Fact]
    public void Accept_ChangesStatusAndResponseTimestamp()
    {
        var invitation = CreateInvitation();
        var acceptedAt = Created.AddDays(1);

        invitation.Accept(acceptedAt);

        Assert.Equal(InvitationStatus.Accepted, invitation.Status);
        Assert.Equal(acceptedAt.UtcDateTime, invitation.RespondedAt);
    }

    [Fact]
    public void Accept_RejectsExpiredInvitation()
    {
        var invitation = CreateInvitation();

        var exception = Assert.Throws<DomainException>(() =>
            invitation.Accept(Created.AddDays(7)));

        Assert.Equal("invitation_expired", exception.Code);
        Assert.Equal(InvitationStatus.Pending, invitation.Status);
        Assert.Null(invitation.RespondedAt);
    }

    [Fact]
    public void Decline_RejectsExpiredInvitation()
    {
        var invitation = CreateInvitation();

        var exception = Assert.Throws<DomainException>(() =>
            invitation.Decline(Created.AddDays(7)));

        Assert.Equal("invitation_expired", exception.Code);
        Assert.Equal(InvitationStatus.Pending, invitation.Status);
        Assert.Null(invitation.RespondedAt);
    }

    [Fact]
    public void Accept_RejectsAcceptedExpiredInvitationAsNotPending()
    {
        var invitation = CreateInvitation();
        invitation.Accept(Created.AddDays(1));

        var exception = Assert.Throws<DomainException>(() =>
            invitation.Accept(Created.AddDays(7)));

        Assert.Equal("invitation_not_pending", exception.Code);
    }

    [Fact]
    public void Decline_RejectsDeclinedExpiredInvitationAsNotPending()
    {
        var invitation = CreateInvitation();
        invitation.Decline(Created.AddDays(1));

        var exception = Assert.Throws<DomainException>(() =>
            invitation.Decline(Created.AddDays(7)));

        Assert.Equal("invitation_not_pending", exception.Code);
    }

    [Theory]
    [InlineData(nameof(GroupInvitation.Decline))]
    [InlineData(nameof(GroupInvitation.Cancel))]
    public void PendingTransitions_ChangeStatus(string transition)
    {
        var invitation = CreateInvitation();
        var respondedAt = Created.AddDays(1);

        if (transition == nameof(GroupInvitation.Decline))
        {
            invitation.Decline(respondedAt);
            Assert.Equal(InvitationStatus.Declined, invitation.Status);
        }
        else
        {
            invitation.Cancel(respondedAt);
            Assert.Equal(InvitationStatus.Cancelled, invitation.Status);
        }

        Assert.Equal(respondedAt.UtcDateTime, invitation.RespondedAt);
    }

    [Fact]
    public void NonPendingInvitation_CannotTransition()
    {
        var invitation = CreateInvitation();
        invitation.Accept(Created.AddDays(1));

        var exception = Assert.Throws<DomainException>(() => invitation.Cancel(Created.AddDays(2)));

        Assert.Equal("invitation_not_pending", exception.Code);
    }

    [Fact]
    public void Create_RejectsEmptyIds()
    {
        Assert.Throws<ArgumentException>(() =>
            GroupInvitation.Create(Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), Created));
        Assert.Throws<ArgumentException>(() =>
            GroupInvitation.Create(Guid.NewGuid(), Guid.Empty, Guid.NewGuid(), Created));
        Assert.Throws<ArgumentException>(() =>
            GroupInvitation.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.Empty, Created));
    }

    private static GroupInvitation CreateInvitation() =>
        GroupInvitation.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Created);
}
