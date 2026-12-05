using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Questify.Application.Abstractions;
using Questify.Domain.Entities;
using Questify.Domain.ValueObjects;
using Questify.Infrastructure.Data;
using Questify.Infrastructure.Repositories;
using Xunit;

namespace Questify.IntegrationTests;

public sealed class ActivityRepositoryTests : IClassFixture<QuestifyApiFactory>
{
    private readonly QuestifyApiFactory _factory;

    public ActivityRepositoryTests(QuestifyApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task GroupActivityQueries_ExcludeActivitiesFromArchivedGroups()
    {
        var userId = await SeedUserAsync();
        await using var seedContext = CreateDbContext();

        var activeGroup = Group.Create("Active group", null, "UTC", DateTimeOffset.UtcNow);
        var archivedGroup = Group.Create("Archived group", null, "UTC", DateTimeOffset.UtcNow);
        archivedGroup.Archive(DateTimeOffset.UtcNow);
        var activeMember = GroupMember.CreateLeader(activeGroup.Id, userId, DateTimeOffset.UtcNow);
        var archivedMember = GroupMember.CreateLeader(archivedGroup.Id, userId, DateTimeOffset.UtcNow);
        var activeActivity = CreateActivity(activeGroup.Id, userId);
        var archivedActivity = CreateActivity(archivedGroup.Id, userId);

        seedContext.Groups.AddRange(activeGroup, archivedGroup);
        seedContext.GroupMembers.AddRange(activeMember, archivedMember);
        seedContext.Activities.AddRange(activeActivity, archivedActivity);
        await seedContext.SaveChangesAsync();

        await using var dbContext = CreateDbContext();
        var repository = (IActivityRepository)new ActivityRepository(dbContext);

        var listed = await repository.ListVisibleGroupActivitiesAsync(
            activeGroup.Id,
            userId,
            CancellationToken.None);
        var archivedListed = await repository.ListVisibleGroupActivitiesAsync(
            archivedGroup.Id,
            userId,
            CancellationToken.None);
        var memberResult = await repository.FindGroupActivityForMemberAsync(
            archivedGroup.Id,
            archivedActivity.Id,
            userId,
            CancellationToken.None);
        var leaderResult = await repository.FindGroupActivityForLeaderAsync(
            archivedGroup.Id,
            archivedActivity.Id,
            userId,
            CancellationToken.None);

        Assert.Contains(listed, activity => activity.Id == activeActivity.Id);
        Assert.Null(memberResult);
        Assert.Null(leaderResult);
        Assert.DoesNotContain(listed, activity => activity.Id == archivedActivity.Id);
        Assert.Empty(archivedListed);
        Assert.Empty(dbContext.ChangeTracker.Entries<Activity>());
    }

    private static Activity CreateActivity(Guid groupId, Guid userId) =>
        Activity.Create(
            ActivityDraft.ForGroup(
                groupId,
                userId,
                new ActivityDetails(
                    "Group activity",
                    null,
                    ActivityCategory.Health,
                    Weight.Create(1),
                    Difficulty.Create(1)),
                new ActivitySchedule(
                    30,
                    10,
                    RecurrenceRule.Create(
                        RecurrenceType.None,
                        new DateOnly(2027, 1, 1),
                        null,
                        null,
                        null,
                        new DateOnly(2027, 1, 1)))),
            DateTimeOffset.UtcNow);

    private async Task<Guid> SeedUserAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var user = User.Create(
            $"activity-repository-{suffix}@example.com",
            $"activity_repository_{suffix}",
            "Activity Repository User",
            "hash",
            "UTC",
            DateTimeOffset.UtcNow);
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
        return user.Id;
    }

    private QuestifyDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<QuestifyDbContext>()
            .UseNpgsql(_factory.DatabaseConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options;
        return new QuestifyDbContext(options);
    }
}
