using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Questify.IntegrationTests;

public sealed class UserProfileTests : IClassFixture<QuestifyApiFactory>, IAsyncLifetime
{
    private readonly QuestifyApiFactory _factory;

    public UserProfileTests(QuestifyApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task UpdateProfile_PersistsChangesAndKeepsProtectedFields()
    {
        using var client = _factory.CreateClient();
        var registered = await RegisterAsync(client, "profile");
        var before = await GetProfileAsync(client, registered.AccessToken);

        var forgedId = Guid.NewGuid();
        var updateResponse = await UpdateProfileAsync(client, registered.AccessToken, new
        {
            displayName = "Novo Nome",
            timeZoneId = "America/New_York",
            id = forgedId,
            email = "hacker@example.com",
            username = "hacker",
            passwordHash = "forged"
        });

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var updatedPayload = await ReadProfileResponseAsync(updateResponse);
        Assert.Equal(before.Id, updatedPayload.Id);
        Assert.Equal("Novo Nome", updatedPayload.DisplayName);
        Assert.Equal("America/New_York", updatedPayload.TimeZoneId);
        Assert.Equal(before.Email, updatedPayload.Email);
        Assert.Equal(before.Username, updatedPayload.Username);
        Assert.NotEqual(forgedId, updatedPayload.Id);

        var after = await GetProfileAsync(client, registered.AccessToken);
        Assert.Equal("Novo Nome", after.DisplayName);
        Assert.Equal("America/New_York", after.TimeZoneId);
        Assert.Equal(before.Id, after.Id);
        Assert.Equal(before.Email, after.Email);
        Assert.Equal(before.Username, after.Username);
        Assert.NotEqual(forgedId, after.Id);
    }

    [Fact]
    public async Task UpdateProfile_DoesNotAffectOtherAuthenticatedUser()
    {
        using var firstClient = _factory.CreateClient();
        using var secondClient = _factory.CreateClient();

        var firstUser = await RegisterAsync(firstClient, "first");
        var secondUser = await RegisterAsync(secondClient, "second");
        var secondBefore = await GetProfileAsync(secondClient, secondUser.AccessToken);

        var updateResponse = await UpdateProfileAsync(firstClient, firstUser.AccessToken, new
        {
            displayName = "Primeiro Atualizado",
            timeZoneId = "America/Los_Angeles"
        });

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var firstAfter = await GetProfileAsync(firstClient, firstUser.AccessToken);
        var secondAfter = await GetProfileAsync(secondClient, secondUser.AccessToken);

        Assert.Equal(firstUser.User.Id, firstAfter.Id);
        Assert.Equal("Primeiro Atualizado", firstAfter.DisplayName);
        Assert.Equal("America/Los_Angeles", firstAfter.TimeZoneId);

        Assert.Equal(secondBefore.Id, secondAfter.Id);
        Assert.Equal(secondBefore.Email, secondAfter.Email);
        Assert.Equal(secondBefore.Username, secondAfter.Username);
        Assert.Equal(secondBefore.DisplayName, secondAfter.DisplayName);
        Assert.Equal(secondBefore.TimeZoneId, secondAfter.TimeZoneId);
        Assert.NotEqual(firstAfter.Id, secondAfter.Id);
    }

    private static async Task<RegisterResponseContract> RegisterAsync(HttpClient client, string prefix)
    {
        var request = CreateRegisterRequest(prefix);
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var payload = await ReadJsonAsync(response);
        var accessToken = payload.RootElement.GetProperty("accessToken").GetString();

        Assert.False(string.IsNullOrWhiteSpace(accessToken));
        return new RegisterResponseContract(
            ReadProfile(payload.RootElement.GetProperty("user")),
            accessToken!);
    }

    private static async Task<UserProfileContract> GetProfileAsync(HttpClient client, string accessToken)
    {
        SetBearer(client, accessToken);
        var response = await client.GetAsync(new Uri("/api/v1/users/me", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadProfileResponseAsync(response);
    }

    private static async Task<HttpResponseMessage> UpdateProfileAsync(HttpClient client, string accessToken, object request)
    {
        SetBearer(client, accessToken);
        return await client.PutAsJsonAsync("/api/v1/users/me", request);
    }

    private static RegisterRequestContract CreateRegisterRequest(string prefix)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        return new RegisterRequestContract(
            $"{prefix}.{suffix}@example.com",
            $"{prefix}_{suffix}",
            $"Usuário {suffix}",
            "Senha-forte-123!",
            "America/Sao_Paulo");
    }

    private static async Task<UserProfileContract> ReadProfileResponseAsync(HttpResponseMessage response)
    {
        using var payload = await ReadJsonAsync(response);
        return ReadProfile(payload.RootElement);
    }

    private static UserProfileContract ReadProfile(JsonElement profileElement)
    {
        return new UserProfileContract(
            profileElement.GetProperty("id").GetGuid(),
            profileElement.GetProperty("email").GetString() ?? string.Empty,
            profileElement.GetProperty("username").GetString() ?? string.Empty,
            profileElement.GetProperty("displayName").GetString() ?? string.Empty,
            profileElement.GetProperty("timeZoneId").GetString() ?? string.Empty);
    }

    private static Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response)
    {
        return response.Content.ReadFromJsonAsync<JsonDocument>()!;
    }

    private static void SetBearer(HttpClient client, string accessToken)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
    }

    public Task InitializeAsync()
    {
        return _factory.ResetDatabaseAsync();
    }

    public Task DisposeAsync()
    {
        return Task.CompletedTask;
    }

    private sealed record RegisterRequestContract(
        string Email,
        string Username,
        string DisplayName,
        string Password,
        string TimeZoneId);

    private sealed record RegisterResponseContract(
        UserProfileContract User,
        string AccessToken);

    private sealed record UserProfileContract(
        Guid Id,
        string Email,
        string Username,
        string DisplayName,
        string TimeZoneId);
}
