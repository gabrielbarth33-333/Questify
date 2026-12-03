using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Questify.Domain.Entities;
using Questify.Infrastructure.Data;
using Questify.Infrastructure.Repositories;
using Xunit;

namespace Questify.IntegrationTests;

public sealed class GroupRepositoryTests : IClassFixture<QuestifyApiFactory>
{
    private readonly QuestifyApiFactory _factory;

    public GroupRepositoryTests(QuestifyApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task CountActiveGroupsCounts_active_memberships_not_only_leaders()
    {
        var userId = await SeedUserAsync();

        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        var group = Group.Create("Membro", null, "UTC", DateTimeOffset.UtcNow);
        dbContext.Groups.Add(group);
        dbContext.GroupMembers.Add(GroupMember.CreateMember(
            group.Id,
            userId,
            DateTimeOffset.UtcNow));
        await dbContext.SaveChangesAsync();

        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        var repository = new GroupRepository(dbContext);

        var count = await repository.CountActiveMembershipsAsync(userId, CancellationToken.None);

        Assert.Equal(1, count);
        await transaction.RollbackAsync();
    }

    [Fact]
    public async Task CountActiveGroups_serializes_concurrent_creation_checks()
    {
        var userId = await SeedUserAsync();

        await using var firstContext = CreateDbContext();
        await using var secondContext = CreateDbContext();
        await using var firstTransaction = await firstContext.Database.BeginTransactionAsync();
        await using var secondTransaction = await secondContext.Database.BeginTransactionAsync();

        var firstRepository = new GroupRepository(firstContext);
        var secondRepository = new GroupRepository(secondContext);
        Assert.Equal(0, await firstRepository.CountActiveMembershipsAsync(userId, CancellationToken.None));

        var group = Group.Create("Concorrente", null, "UTC", DateTimeOffset.UtcNow);
        firstContext.Groups.Add(group);
        firstContext.GroupMembers.Add(GroupMember.CreateLeader(
            group.Id,
            userId,
            DateTimeOffset.UtcNow));
        await firstContext.SaveChangesAsync();

        var secondCountTask = secondRepository.CountActiveMembershipsAsync(
            userId,
            CancellationToken.None);
        var completed = await Task.WhenAny(secondCountTask, Task.Delay(TimeSpan.FromSeconds(2)));
        Assert.NotSame(secondCountTask, completed);

        await firstTransaction.CommitAsync();

        Assert.Equal(1, await secondCountTask);
        await secondTransaction.RollbackAsync();
    }

    private async Task<Guid> SeedUserAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var user = User.Create(
            $"user-{suffix}@example.com",
            $"user_{suffix}",
            "Test User",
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
