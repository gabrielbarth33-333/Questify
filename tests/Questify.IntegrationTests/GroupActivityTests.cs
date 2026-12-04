using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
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
        var token = await RegisterAsync(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var group = await client.PostAsJsonAsync(
            "/api/v1/groups",
            new { name = "Atividades", description = (string?)null, timeZoneId = "UTC" });
        Assert.Equal(HttpStatusCode.Created, group.StatusCode);
        using var groupJson = await JsonDocument.ParseAsync(await group.Content.ReadAsStreamAsync());
        var groupId = groupJson.RootElement.GetProperty("id").GetGuid();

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

    private static async Task<string> RegisterAsync(HttpClient client)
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
        return json.RootElement.GetProperty("accessToken").GetString()!;
    }
}
