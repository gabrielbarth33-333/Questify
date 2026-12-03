using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Questify.Domain.Entities;
using Questify.Infrastructure.Data;
using Questify.Infrastructure.Repositories;
using Xunit;

#pragma warning disable CA2234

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

    [Fact]
    public async Task Membership_routes_create_list_remove_and_enforce_isolation_over_http()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient, "member-leader");
        SetBearer(leaderClient, leader.Token);
        var create = await leaderClient.PostAsJsonAsync(
            "/api/v1/groups",
            new { name = "Membros HTTP", description = (string?)null, timeZoneId = "UTC" });
        using var groupJson = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var groupId = groupJson.RootElement.GetProperty("id").GetGuid();

        using var memberClient = factory.CreateClient();
        var member = await RegisterAsync(memberClient, "member-target");
        SetBearer(memberClient, member.Token);
        Assert.Equal(HttpStatusCode.NoContent, (await leaderClient.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/invitations",
            new { usernameOrEmail = member.Username })).StatusCode);

        var received = await memberClient.GetAsync("/api/v1/users/me/invitations");
        Assert.Equal(HttpStatusCode.OK, received.StatusCode);
        using var invitations = await JsonDocument.ParseAsync(await received.Content.ReadAsStreamAsync());
        var invitationId = invitations.RootElement.EnumerateArray().Single().GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await memberClient.PostAsync(
            $"/api/v1/users/me/invitations/{invitationId}/accept", null)).StatusCode);

        var members = await leaderClient.GetAsync($"/api/v1/groups/{groupId}/members");
        Assert.Equal(HttpStatusCode.OK, members.StatusCode);
        using var memberJson = await JsonDocument.ParseAsync(await members.Content.ReadAsStreamAsync());
        Assert.Contains(memberJson.RootElement.EnumerateArray(), item => item.GetProperty("userId").GetGuid() == member.UserId);
        Assert.Equal(HttpStatusCode.NoContent, (await leaderClient.DeleteAsync(
            $"/api/v1/groups/{groupId}/members/{member.UserId}")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await memberClient.GetAsync(
            $"/api/v1/groups/{groupId}/members")).StatusCode);
    }

    [Fact]
    public async Task Leader_cannot_leave_and_anonymous_member_routes_are_rejected()
    {
        using var client = factory.CreateClient();
        var leader = await RegisterAsync(client, "member-leader-rule");
        SetBearer(client, leader.Token);
        var create = await client.PostAsJsonAsync(
            "/api/v1/groups",
            new { name = "Regra", description = (string?)null, timeZoneId = "UTC" });
        using var group = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var groupId = group.RootElement.GetProperty("id").GetGuid();

        var leave = await client.PostAsync($"/api/v1/groups/{groupId}/leave", null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, leave.StatusCode);
        Assert.Equal("leader_cannot_leave", await ReadCodeAsync(leave));

        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(
            $"/api/v1/groups/{groupId}/members")).StatusCode);
    }

    [Fact]
    public async Task Archive_then_remove_member_returns_not_found_without_removing_membership()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient, "arc-remove-lead");
        SetBearer(leaderClient, leader.Token);
        var groupResponse = await leaderClient.PostAsJsonAsync(
            "/api/v1/groups",
            new { name = "Archive remove", description = (string?)null, timeZoneId = "UTC" });
        using var group = await JsonDocument.ParseAsync(await groupResponse.Content.ReadAsStreamAsync());
        var groupId = group.RootElement.GetProperty("id").GetGuid();

        using var memberClient = factory.CreateClient();
        var member = await RegisterAsync(memberClient, "arc-remove-memb");
        SetBearer(memberClient, member.Token);
        Assert.Equal(HttpStatusCode.NoContent, (await leaderClient.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/invitations",
            new { usernameOrEmail = member.Username })).StatusCode);
        using var invitations = await JsonDocument.ParseAsync(
            await (await memberClient.GetAsync("/api/v1/users/me/invitations")).Content.ReadAsStreamAsync());
        var invitationId = invitations.RootElement.EnumerateArray().Single().GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent,
            (await memberClient.PostAsync($"/api/v1/users/me/invitations/{invitationId}/accept", null)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent,
            (await leaderClient.PostAsync($"/api/v1/groups/{groupId}/archive", null)).StatusCode);
        var remove = await leaderClient.DeleteAsync(
            $"/api/v1/groups/{groupId}/members/{member.UserId}");

        Assert.Equal(HttpStatusCode.NotFound, remove.StatusCode);
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        Assert.True(await dbContext.GroupMembers.AnyAsync(item =>
            item.GroupId == groupId && item.UserId == member.UserId));
    }

    [Fact]
    public async Task Archive_then_leave_returns_not_found_without_removing_membership()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient, "arc-leave-lead");
        SetBearer(leaderClient, leader.Token);
        var groupResponse = await leaderClient.PostAsJsonAsync(
            "/api/v1/groups",
            new { name = "Archive leave", description = (string?)null, timeZoneId = "UTC" });
        using var group = await JsonDocument.ParseAsync(await groupResponse.Content.ReadAsStreamAsync());
        var groupId = group.RootElement.GetProperty("id").GetGuid();

        using var memberClient = factory.CreateClient();
        var member = await RegisterAsync(memberClient, "arc-leave-memb");
        SetBearer(memberClient, member.Token);
        Assert.Equal(HttpStatusCode.NoContent, (await leaderClient.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/invitations",
            new { usernameOrEmail = member.Username })).StatusCode);
        using var invitations = await JsonDocument.ParseAsync(
            await (await memberClient.GetAsync("/api/v1/users/me/invitations")).Content.ReadAsStreamAsync());
        var invitationId = invitations.RootElement.EnumerateArray().Single().GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent,
            (await memberClient.PostAsync($"/api/v1/users/me/invitations/{invitationId}/accept", null)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent,
            (await leaderClient.PostAsync($"/api/v1/groups/{groupId}/archive", null)).StatusCode);
        var leave = await memberClient.PostAsync($"/api/v1/groups/{groupId}/leave", null);

        Assert.Equal(HttpStatusCode.NotFound, leave.StatusCode);
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        Assert.True(await dbContext.GroupMembers.AnyAsync(item =>
            item.GroupId == groupId && item.UserId == member.UserId));
    }

    private static async Task<RegisteredUser> RegisterAsync(HttpClient client, string prefix)
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = $"{prefix}.{suffix}@example.com",
            username = $"{prefix.Replace("-", "_", StringComparison.Ordinal)}_{suffix}",
            displayName = prefix,
            password = "Senha-forte-123!",
            timeZoneId = "UTC"
        });
        response.EnsureSuccessStatusCode();
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var user = json.RootElement.GetProperty("user");
        return new RegisteredUser(
            json.RootElement.GetProperty("accessToken").GetString()!,
            user.GetProperty("id").GetGuid(),
            user.GetProperty("username").GetString()!);
    }

    private static void SetBearer(HttpClient client, string token) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    private static async Task<string?> ReadCodeAsync(HttpResponseMessage response)
    {
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        return json.RootElement.GetProperty("code").GetString();
    }

    private sealed record RegisteredUser(string Token, Guid UserId, string Username);
}
