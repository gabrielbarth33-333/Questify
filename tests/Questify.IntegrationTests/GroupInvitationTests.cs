using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Questify.Application.Abstractions;
using Questify.Domain.Entities;
using Questify.Infrastructure.Data;
using Questify.Infrastructure.Repositories;
using Questify.Domain.ValueObjects;
using Xunit;

namespace Questify.IntegrationTests;

public sealed class GroupInvitationTests : IClassFixture<QuestifyApiFactory>
{
    private readonly QuestifyApiFactory factory;

    public GroupInvitationTests(QuestifyApiFactory factory)
    {
        this.factory = factory;
    }

    [Fact]
    public async Task Expired_pending_invitation_is_not_considered_pending_at_the_supplied_time()
    {
        await factory.ResetDatabaseAsync();
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        var now = QuestifyApiFactory.DefaultUtcNow;
        var leader = User.Create(
            $"leader-{Guid.NewGuid():N}@example.com",
            $"leader_{Guid.NewGuid():N}"[..30],
            "Leader",
            "hash",
            "UTC",
            now);
        var target = User.Create(
            $"target-{Guid.NewGuid():N}@example.com",
            $"target_{Guid.NewGuid():N}"[..30],
            "Target",
            "hash",
            "UTC",
            now);
        var group = Group.Create("Invitations", null, "UTC", now);
        dbContext.Users.AddRange(leader, target);
        dbContext.Groups.Add(group);
        dbContext.GroupMembers.Add(GroupMember.CreateLeader(group.Id, leader.Id, now));
        dbContext.GroupInvitations.Add(
            GroupInvitation.Create(group.Id, target.Id, leader.Id, now.AddDays(-8)));
        await dbContext.SaveChangesAsync();

        IGroupInvitationRepository repository = new GroupInvitationRepository(dbContext);

        Assert.False(await repository.ExistsPendingAsync(
            group.Id,
            target.Id,
            now,
            CancellationToken.None));
        Assert.True(await dbContext.GroupInvitations
            .AsNoTracking()
            .AnyAsync(invitation => invitation.Status == InvitationStatus.Pending));
    }
}
