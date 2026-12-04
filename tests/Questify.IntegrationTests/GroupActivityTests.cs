using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Questify.Infrastructure.Data;
using Xunit;

namespace Questify.IntegrationTests;

public sealed class GroupActivityTests : IClassFixture<QuestifyApiFactory>
{
    private readonly QuestifyApiFactory factory;

    public GroupActivityTests(QuestifyApiFactory factory) => this.factory = factory;

    [Fact]
    public async Task Leader_can_create_and_list_group_activities()
    {
        using var client = factory.CreateClient();
        var leader = await RegisterAsync(client);
        SetBearer(client, leader.Token);

        var groupId = await CreateGroupAsync(client, "Atividades");

        var create = await client.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities",
            new
            {
                title = "Estudar C#",
                description = "Descrição",
                category = "Studies",
                weight = 3,
                difficulty = 3,
                estimatedDurationMinutes = 30,
                recurrence = new
                {
                    type = "None",
                    startDate = DateOnly.FromDateTime(factory.Clock.GetUtcNow().UtcDateTime)
                }
            });

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var activity = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        Assert.Equal("Group", activity.RootElement.GetProperty("scope").GetString());
        Assert.Equal(groupId, activity.RootElement.GetProperty("groupId").GetGuid());

        var list = await client.GetAsync(new Uri($"/api/v1/groups/{groupId}/activities", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        using var listed = await JsonDocument.ParseAsync(await list.Content.ReadAsStreamAsync());
        Assert.Contains(listed.RootElement.EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == activity.RootElement.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Member_cannot_create_group_activity()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient);
        SetBearer(leaderClient, leader.Token);
        var groupId = await CreateGroupAsync(leaderClient, "Membros");

        using var memberClient = factory.CreateClient();
        var member = await RegisterAsync(memberClient);
        SetBearer(memberClient, member.Token);
        await InviteAndAcceptAsync(leaderClient, memberClient, member.Username, groupId);

        var response = await memberClient.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities", ValidRequest("Membro"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Non_member_cannot_create_group_activity()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient);
        SetBearer(leaderClient, leader.Token);
        var groupId = await CreateGroupAsync(leaderClient, "Isolamento");

        using var otherClient = factory.CreateClient();
        var other = await RegisterAsync(otherClient);
        SetBearer(otherClient, other.Token);

        var response = await otherClient.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities", ValidRequest("Fora"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Invalid_group_activity_request_returns_bad_request()
    {
        using var client = factory.CreateClient();
        var leader = await RegisterAsync(client);
        SetBearer(client, leader.Token);
        var groupId = await CreateGroupAsync(client, "Inválida");

        var response = await client.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities", ValidRequest("x"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_error", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task Evaluator_failure_returns_unavailable_without_persistence()
    {
        using var client = factory.CreateClient();
        var leader = await RegisterAsync(client);
        SetBearer(client, leader.Token);
        var groupId = await CreateGroupAsync(client, "Avaliador");
        var before = await CountRowsAsync();

        var response = await client.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities", ValidRequest("[[falha]] tarefa"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("ai_evaluation_unavailable", await ReadProblemCodeAsync(response));
        Assert.Equal(before, await CountRowsAsync());
    }

    [Fact]
    public async Task Active_group_activity_limit_returns_unprocessable_entity()
    {
        using var client = factory.CreateClient();
        var leader = await RegisterAsync(client);
        SetBearer(client, leader.Token);
        var groupId = await CreateGroupAsync(client, "Limite");
        await SeedActiveGroupActivitiesAsync(groupId, leader.UserId, 50);

        var response = await client.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities", ValidRequest("Limite"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("activity_limit_reached", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task Leader_can_update_and_archive_group_activity()
    {
        using var client = factory.CreateClient();
        var leader = await RegisterAsync(client);
        SetBearer(client, leader.Token);
        var groupId = await CreateGroupAsync(client, "Editar");
        var create = await client.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities", ValidRequest("Original"));
        using var created = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var activityId = created.RootElement.GetProperty("id").GetGuid();

        var update = await client.PutAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities/{activityId}", ValidRequest("Atualizada"));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var archive = await client.DeleteAsync(
            new Uri($"/api/v1/groups/{groupId}/activities/{activityId}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NoContent, archive.StatusCode);

        var list = await client.GetAsync(
            new Uri($"/api/v1/groups/{groupId}/activities", UriKind.Relative));
        using var listed = await JsonDocument.ParseAsync(await list.Content.ReadAsStreamAsync());
        Assert.DoesNotContain(listed.RootElement.EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == activityId);
    }

    [Fact]
    public async Task Update_with_null_recurrence_returns_validation_error()
    {
        using var client = factory.CreateClient();
        var leader = await RegisterAsync(client);
        SetBearer(client, leader.Token);
        var groupId = await CreateGroupAsync(client, "Recorrência inválida");
        var create = await client.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities", ValidRequest("Original"));
        using var created = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var activityId = created.RootElement.GetProperty("id").GetGuid();

        var response = await client.PutAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities/{activityId}",
            new
            {
                title = "Alterada",
                description = "Descrição",
                category = "Studies",
                weight = 3,
                difficulty = 3,
                estimatedDurationMinutes = 30,
                recurrence = (object?)null
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_error", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task Member_cannot_update_or_archive_group_activity()
    {
        using var leaderClient = factory.CreateClient();
        var leader = await RegisterAsync(leaderClient);
        SetBearer(leaderClient, leader.Token);
        var groupId = await CreateGroupAsync(leaderClient, "Membro editar");
        var create = await leaderClient.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities", ValidRequest("Original"));
        using var created = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var activityId = created.RootElement.GetProperty("id").GetGuid();

        using var memberClient = factory.CreateClient();
        var member = await RegisterAsync(memberClient);
        SetBearer(memberClient, member.Token);
        await InviteAndAcceptAsync(leaderClient, memberClient, member.Username, groupId);

        var update = await memberClient.PutAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities/{activityId}", ValidRequest("Alterada"));
        Assert.Equal(HttpStatusCode.Forbidden, update.StatusCode);
        var archive = await memberClient.DeleteAsync(
            new Uri($"/api/v1/groups/{groupId}/activities/{activityId}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Forbidden, archive.StatusCode);
    }

    private static async Task<RegisteredUser> RegisterAsync(HttpClient client)
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = $"group-activity.{suffix}@example.com",
            username = $"group_activity_{suffix}",
            displayName = "Group activity",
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

    private static async Task<Guid> CreateGroupAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync(
            "/api/v1/groups",
            new { name, description = (string?)null, timeZoneId = "UTC" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task InviteAndAcceptAsync(
        HttpClient leaderClient,
        HttpClient memberClient,
        string username,
        Guid groupId)
    {
        Assert.Equal(HttpStatusCode.NoContent, (await leaderClient.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/invitations",
            new { usernameOrEmail = username })).StatusCode);
        using var invitations = await JsonDocument.ParseAsync(
            await (await memberClient.GetAsync(
                new Uri("/api/v1/users/me/invitations", UriKind.Relative))).Content.ReadAsStreamAsync());
        var invitationId = invitations.RootElement.EnumerateArray().Single().GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent,
            (await memberClient.PostAsync(
                new Uri($"/api/v1/users/me/invitations/{invitationId}/accept", UriKind.Relative),
                null)).StatusCode);
    }

    private static object ValidRequest(string title) => new
    {
        title,
        description = "Descrição",
        category = "Studies",
        weight = 3,
        difficulty = 3,
        estimatedDurationMinutes = 30,
        recurrence = new
        {
            type = "None",
            startDate = new DateOnly(2030, 12, 1)
        }
    };

    private async Task<(int Activities, int Evaluations)> CountRowsAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        return (
            await db.Activities.CountAsync(),
            await db.ActivityEvaluations.CountAsync());
    }

    private async Task SeedActiveGroupActivitiesAsync(Guid groupId, Guid userId, int count)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        var now = factory.Clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now);
        for (var index = 0; index < count; index++)
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "activities"
                    ("id", "owner_user_id", "created_by_user_id", "title", "description",
                     "category", "weight", "difficulty", "estimated_duration_minutes", "xp_reward",
                     "recurrence_type", "recurrence_start_date", "recurrence_end_date",
                     "recurrence_days_of_week", "recurrence_day_of_month", "status",
                     "created_at", "updated_at", "archived_at", "group_id")
                VALUES
                    ({Guid.NewGuid()}, {null}, {userId}, {$"Grupo {index}"}, {null},
                     {"Studies"}, {3}, {3}, {30}, {10}, {"None"}, {today}, {null},
                     {0}, {null}, {"Active"}, {now}, {now}, {null}, {groupId});
                """);
        }
    }

    private static void SetBearer(HttpClient client, string token) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    private static async Task<string?> ReadProblemCodeAsync(HttpResponseMessage response)
    {
        using var json = await response.Content.ReadFromJsonAsync<JsonDocument>();
        return json!.RootElement.GetProperty("code").GetString();
    }

    private sealed record RegisteredUser(string Token, Guid UserId, string Username);
}
