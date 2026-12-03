using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

#pragma warning disable CA2234

namespace Questify.IntegrationTests;

public sealed class GroupManagementTests : IClassFixture<QuestifyApiFactory>
{
    private readonly QuestifyApiFactory _factory;

    public GroupManagementTests(QuestifyApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Create_list_get_update_and_archive_are_exposed_over_http()
    {
        using var client = _factory.CreateClient();
        var user = await RegisterAsync(client, "group-management");
        SetBearer(client, user.AccessToken);

        var create = await client.PostAsJsonAsync(
            "/api/v1/groups",
            new { name = "Estudos", description = "Inicial", timeZoneId = "UTC" });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var created = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var groupId = created.RootElement.GetProperty("id").GetGuid();
        Assert.Equal("Estudos", created.RootElement.GetProperty("name").GetString());

        var list = await client.GetAsync("/api/v1/groups");
        Assert.True(list.IsSuccessStatusCode, await list.Content.ReadAsStringAsync());
        using var listed = await JsonDocument.ParseAsync(await list.Content.ReadAsStreamAsync());
        Assert.Contains(listed.RootElement.EnumerateArray(), item => item.GetProperty("id").GetGuid() == groupId);

        var get = await client.GetAsync($"/api/v1/groups/{groupId}");
        Assert.True(get.IsSuccessStatusCode, await get.Content.ReadAsStringAsync());

        var update = await client.PutAsJsonAsync(
            $"/api/v1/groups/{groupId}",
            new { name = "Estudos atualizados", description = (string?)null, timeZoneId = "UTC" });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        using var updated = await JsonDocument.ParseAsync(await update.Content.ReadAsStreamAsync());
        Assert.Equal("Estudos atualizados", updated.RootElement.GetProperty("name").GetString());

        var archive = await client.PostAsync($"/api/v1/groups/{groupId}/archive", null);
        Assert.Equal(HttpStatusCode.NoContent, archive.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/groups/{groupId}")).StatusCode);
    }

    [Fact]
    public async Task Groups_are_isolated_and_mutations_require_the_leader()
    {
        using var ownerClient = _factory.CreateClient();
        var owner = await RegisterAsync(ownerClient, "group-owner");
        SetBearer(ownerClient, owner.AccessToken);
        var create = await ownerClient.PostAsJsonAsync(
            "/api/v1/groups",
            new { name = "Privado", description = (string?)null, timeZoneId = "UTC" });
        using var created = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var groupId = created.RootElement.GetProperty("id").GetGuid();

        using var otherClient = _factory.CreateClient();
        var other = await RegisterAsync(otherClient, "group-other");
        SetBearer(otherClient, other.AccessToken);

        var otherGet = await otherClient.GetAsync($"/api/v1/groups/{groupId}");
        Assert.True(otherGet.StatusCode == HttpStatusCode.NotFound, await otherGet.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await otherClient.PutAsJsonAsync(
            $"/api/v1/groups/{groupId}",
            new { name = "Não permitido", description = (string?)null, timeZoneId = "UTC" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherClient.PostAsync(
            $"/api/v1/groups/{groupId}/archive", null)).StatusCode);
    }

    [Theory]
    [InlineData("ab", "UTC")]
    [InlineData("Estudos", "Invalid/TimeZone")]
    public async Task Create_group_with_invalid_payload_returns_validation_error(
        string name,
        string timeZoneId)
    {
        using var client = _factory.CreateClient();
        var user = await RegisterAsync(client, "g-invalid-create");
        SetBearer(client, user.AccessToken);

        var response = await client.PostAsJsonAsync(
            "/api/v1/groups",
            new { name, description = (string?)null, timeZoneId });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_error", await ReadCodeAsync(response));
    }

    [Theory]
    [InlineData("ab", "UTC")]
    [InlineData("Estudos", "Invalid/TimeZone")]
    public async Task Update_group_with_invalid_payload_returns_validation_error(
        string name,
        string timeZoneId)
    {
        using var client = _factory.CreateClient();
        var user = await RegisterAsync(client, "g-invalid-update");
        SetBearer(client, user.AccessToken);
        var create = await client.PostAsJsonAsync(
            "/api/v1/groups",
            new { name = "Estudos", description = (string?)null, timeZoneId = "UTC" });
        using var created = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var groupId = created.RootElement.GetProperty("id").GetGuid();

        var response = await client.PutAsJsonAsync(
            $"/api/v1/groups/{groupId}",
            new { name, description = (string?)null, timeZoneId });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_error", await ReadCodeAsync(response));
    }

    [Theory]
    [InlineData("GET", "/api/v1/groups")]
    [InlineData("POST", "/api/v1/groups")]
    public async Task Group_endpoints_without_authentication_return_401(string method, string route)
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), route);
        if (method == "POST")
        {
            request.Content = JsonContent.Create(new { name = "Sem auth", description = (string?)null, timeZoneId = "UTC" });
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(request)).StatusCode);
    }

    private static async Task<RegisteredUser> RegisterAsync(HttpClient client, string prefix)
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new
            {
                email = $"{prefix}.{suffix}@example.com",
                username = $"{prefix.Replace("-", "_", StringComparison.Ordinal)}_{suffix}",
                displayName = prefix,
                password = "Senha-forte-123!",
                timeZoneId = "UTC"
            });
        response.EnsureSuccessStatusCode();
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        return new RegisteredUser(json.RootElement.GetProperty("accessToken").GetString()!);
    }

    private static void SetBearer(HttpClient client, string token) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    private static async Task<string?> ReadCodeAsync(HttpResponseMessage response)
    {
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        return json.RootElement.GetProperty("code").GetString();
    }

    private sealed record RegisteredUser(string AccessToken);
}
