using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Questify.Infrastructure.Data;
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
    public async Task GetProfile_WithAuthentication_ReturnsRegisteredDataWithoutSensitiveFields()
    {
        using var client = _factory.CreateClient();
        var registered = await RegisterAsync(client, "profile");
        SetBearer(client, registered.AccessToken);

        var response = await client.GetAsync(new Uri("/api/v1/users/me", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var payload = await ReadJsonAsync(response);
        var profile = ReadProfile(payload.RootElement);

        Assert.Equal(registered.User, profile);
        Assert.False(payload.RootElement.TryGetProperty("password", out _));
        Assert.False(payload.RootElement.TryGetProperty("passwordHash", out _));
        Assert.False(payload.RootElement.TryGetProperty("accessToken", out _));
        Assert.False(payload.RootElement.TryGetProperty("refreshToken", out _));
        Assert.False(payload.RootElement.TryGetProperty("expiresAt", out _));
    }

    [Fact]
    public async Task UpdateProfile_WithProtectedFields_KeepsOnlyAllowedChanges()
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

        using var updatePayload = await ReadJsonAsync(updateResponse);
        var updated = ReadProfile(updatePayload.RootElement);
        Assert.Equal(before.Id, updated.Id);
        Assert.Equal(before.Email, updated.Email);
        Assert.Equal(before.Username, updated.Username);
        Assert.Equal("Novo Nome", updated.DisplayName);
        Assert.Equal("America/New_York", updated.TimeZoneId);
        Assert.NotEqual(forgedId, updated.Id);
        Assert.False(updatePayload.RootElement.TryGetProperty("passwordHash", out _));

        var after = await GetProfileAsync(client, registered.AccessToken);
        Assert.Equal(before.Id, after.Id);
        Assert.Equal(before.Email, after.Email);
        Assert.Equal(before.Username, after.Username);
        Assert.Equal("Novo Nome", after.DisplayName);
        Assert.Equal("America/New_York", after.TimeZoneId);
        Assert.NotEqual(forgedId, after.Id);
    }

    [Theory]
    [InlineData("", "America/Sao_Paulo")]
    [InlineData("A", "America/Sao_Paulo")]
    [InlineData("Nome válido", "Invalid/Zone")]
    public async Task UpdateProfile_WithInvalidPayload_ReturnsBadRequest(
        string displayName,
        string timeZoneId)
    {
        using var client = _factory.CreateClient();
        var registered = await RegisterAsync(client, "invalid");

        SetBearer(client, registered.AccessToken);
        var response = await client.PutAsJsonAsync(
            "/api/v1/users/me",
            new { displayName, timeZoneId });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_error", await ReadProblemCodeAsync(response));
    }

    [Theory]
    [InlineData("GET", "/api/v1/users/me")]
    [InlineData("PUT", "/api/v1/users/me")]
    [InlineData("GET", "/api/v1/users/me/progress")]
    public async Task Endpoints_WithoutAuthorization_ReturnUnauthorized(
        string method,
        string route)
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), route);

        if (string.Equals(method, HttpMethod.Put.Method, StringComparison.OrdinalIgnoreCase))
        {
            request.Content = JsonContent.Create(new
            {
                displayName = "Usuário",
                timeZoneId = "America/Sao_Paulo"
            });
        }

        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetProgress_AfterRegister_ReturnsInitialValues()
    {
        using var client = _factory.CreateClient();
        var registered = await RegisterAsync(client, "progress");

        var progress = await GetProgressAsync(client, registered.AccessToken);
        Assert.Equal(0, progress.TotalXp);
        Assert.Equal(1, progress.Level);
        Assert.Equal(0, progress.XpIntoLevel);
        Assert.Equal(100, progress.XpForNextLevel);
        Assert.Equal(0m, progress.ProgressPercent);
        Assert.Equal(0, progress.CurrentStreak);
        Assert.Equal(0, progress.LongestStreak);
    }

    [Fact]
    public async Task GetProgress_WithDeterministicDatabaseUpdates_ReturnsBoundariesAndExpiredStreak()
    {
        using var client = _factory.CreateClient();
        var registered = await RegisterAsync(client, "boundaries");

        await SetUserProgressAsync(
            registered.User.Id,
            totalXp: 100,
            level: 2,
            currentStreak: 0,
            longestStreak: 0,
            lastActiveDate: null);

        var level2 = await GetProgressAsync(client, registered.AccessToken);
        Assert.Equal(100, level2.TotalXp);
        Assert.Equal(2, level2.Level);
        Assert.Equal(0, level2.XpIntoLevel);
        Assert.Equal(200, level2.XpForNextLevel);
        Assert.Equal(0m, level2.ProgressPercent);

        await SetUserProgressAsync(
            registered.User.Id,
            totalXp: 495000,
            level: 100,
            currentStreak: 0,
            longestStreak: 7,
            lastActiveDate: null);

        var level100 = await GetProgressAsync(client, registered.AccessToken);
        Assert.Equal(495000, level100.TotalXp);
        Assert.Equal(100, level100.Level);
        Assert.Equal(0, level100.XpIntoLevel);
        Assert.Null(level100.XpForNextLevel);
        Assert.Null(level100.ProgressPercent);
        Assert.Equal(7, level100.LongestStreak);

        await SetUserProgressAsync(
            registered.User.Id,
            totalXp: 150,
            level: 2,
            currentStreak: 5,
            longestStreak: 8,
            lastActiveDate: new DateOnly(2000, 1, 1));

        var expiredStreak = await GetProgressAsync(client, registered.AccessToken);
        Assert.Equal(2, expiredStreak.Level);
        Assert.Equal(0, expiredStreak.CurrentStreak);
        Assert.Equal(8, expiredStreak.LongestStreak);
    }

    [Fact]
    public async Task UserData_IsolatedBetweenAuthenticatedUsers()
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

        await SetUserProgressAsync(
            firstUser.User.Id,
            totalXp: 100,
            level: 2,
            currentStreak: 0,
            longestStreak: 0,
            lastActiveDate: null);
        await SetUserProgressAsync(
            secondUser.User.Id,
            totalXp: 300,
            level: 3,
            currentStreak: 0,
            longestStreak: 0,
            lastActiveDate: null);

        var forgedQueryResponse = await GetProgressResponseAsync(
            firstClient,
            firstUser.AccessToken,
            $"/api/v1/users/me/progress?userId={secondUser.User.Id}");
        Assert.Equal(HttpStatusCode.OK, forgedQueryResponse.StatusCode);
        var firstProgress = await ReadProgressResponseAsync(forgedQueryResponse);
        Assert.Equal(100, firstProgress.TotalXp);
        Assert.Equal(2, firstProgress.Level);

        var forgedRouteResponse = await GetProgressResponseAsync(
            firstClient,
            firstUser.AccessToken,
            $"/api/v1/users/{secondUser.User.Id}/progress");
        Assert.Equal(HttpStatusCode.NotFound, forgedRouteResponse.StatusCode);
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
        var response = await GetProfileResponseAsync(client, accessToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadProfileResponseAsync(response);
    }

    private static async Task<HttpResponseMessage> GetProfileResponseAsync(HttpClient client, string accessToken)
    {
        SetBearer(client, accessToken);
        return await client.GetAsync(new Uri("/api/v1/users/me", UriKind.Relative));
    }

    private static async Task<HttpResponseMessage> UpdateProfileAsync(HttpClient client, string accessToken, object request)
    {
        SetBearer(client, accessToken);
        return await client.PutAsJsonAsync("/api/v1/users/me", request);
    }

    private static async Task<UserProgressContract> GetProgressAsync(HttpClient client, string accessToken)
    {
        var response = await GetProgressResponseAsync(client, accessToken, "/api/v1/users/me/progress");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadProgressResponseAsync(response);
    }

    private static async Task<HttpResponseMessage> GetProgressResponseAsync(
        HttpClient client,
        string accessToken,
        string route)
    {
        SetBearer(client, accessToken);
        return await client.GetAsync(new Uri(route, UriKind.Relative));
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

    private static async Task<string?> ReadProblemCodeAsync(HttpResponseMessage response)
    {
        using var payload = await ReadJsonAsync(response);
        return payload.RootElement.GetProperty("code").GetString();
    }

    private static async Task<UserProgressContract> ReadProgressResponseAsync(HttpResponseMessage response)
    {
        using var payload = await ReadJsonAsync(response);
        var root = payload.RootElement;
        return new UserProgressContract(
            root.GetProperty("totalXp").GetInt64(),
            root.GetProperty("level").GetInt32(),
            root.GetProperty("xpIntoLevel").GetInt64(),
            root.GetProperty("xpForNextLevel").ValueKind == JsonValueKind.Null
                ? null
                : root.GetProperty("xpForNextLevel").GetInt64(),
            root.GetProperty("progressPercent").ValueKind == JsonValueKind.Null
                ? null
                : root.GetProperty("progressPercent").GetDecimal(),
            root.GetProperty("currentStreak").GetInt32(),
            root.GetProperty("longestStreak").GetInt32());
    }

    private static void SetBearer(HttpClient client, string accessToken)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
    }

    private async Task SetUserProgressAsync(
        Guid userId,
        long totalXp,
        int level,
        int currentStreak,
        int longestStreak,
        DateOnly? lastActiveDate)
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();

        await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "user_progress"
            SET "total_xp" = {totalXp},
                "level" = {level},
                "current_streak" = {currentStreak},
                "longest_streak" = {longestStreak},
                "last_active_date" = {lastActiveDate},
                "updated_at" = {DateTime.UtcNow}
            WHERE "user_id" = {userId};
            """);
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

    private sealed record UserProgressContract(
        long TotalXp,
        int Level,
        long XpIntoLevel,
        long? XpForNextLevel,
        decimal? ProgressPercent,
        int CurrentStreak,
        int LongestStreak);
}
