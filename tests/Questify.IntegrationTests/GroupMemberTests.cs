using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Questify.Domain.Entities;
using Questify.Infrastructure.Data;
using Questify.Infrastructure.Repositories;
using Xunit;

namespace Questify.IntegrationTests;

public sealed class GroupMemberTests : IClassFixture<QuestifyApiFactory>
{
    private readonly QuestifyApiFactory factory;

    public GroupMemberTests(QuestifyApiFactory factory)
    {
        this.factory = factory;
    }

    [Fact]
    public async Task Removing_membership_preserves_user_progress_and_hides_member()
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        var user = User.Create(
            $"member-{Guid.NewGuid():N}@example.com",
            $"member_{Guid.NewGuid():N}"[..30],
            "Member",
            "hash",
            "UTC",
            DateTimeOffset.UtcNow);
        var progress = UserProgress.Create(user.Id, DateTimeOffset.UtcNow);
        progress.AddXp(125, DateTimeOffset.UtcNow);
        progress.RegisterActivityDay(new DateOnly(2030, 12, 1));
        var group = Group.Create("Estudos", null, "UTC", DateTimeOffset.UtcNow);
        var member = GroupMember.CreateMember(group.Id, user.Id, DateTimeOffset.UtcNow);

        dbContext.Users.Add(user);
        dbContext.UserProgresses.Add(progress);
        dbContext.Groups.Add(group);
        dbContext.GroupMembers.Add(member);
        await dbContext.SaveChangesAsync();

        var repository = new GroupMemberRepository(dbContext);
        var unitOfWork = new UnitOfWork(dbContext);
        await unitOfWork.ExecuteInTransactionAsync(async cancellationToken =>
        {
            await repository.RemoveAsync(member, cancellationToken);
        });

        var removedMembership = await dbContext.GroupMembers
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.GroupId == group.Id && item.UserId == user.Id);
        var persistedProgress = await dbContext.UserProgresses
            .AsNoTracking()
            .SingleAsync(item => item.UserId == user.Id);
        var visibleMembers = await repository.ListMembersAsync(
            group.Id,
            CancellationToken.None);

        Assert.Equal(125, persistedProgress.TotalXp);
        Assert.Equal(1, persistedProgress.CurrentStreak);
        Assert.Null(removedMembership);
        Assert.Empty(visibleMembers);

        dbContext.GroupMembers.Add(
            GroupMember.CreateMember(group.Id, user.Id, DateTimeOffset.UtcNow));
        await dbContext.SaveChangesAsync();

        Assert.NotNull(await dbContext.GroupMembers
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.GroupId == group.Id && item.UserId == user.Id));
    }
}
