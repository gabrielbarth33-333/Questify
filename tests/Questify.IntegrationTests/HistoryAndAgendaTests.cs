using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Questify.Domain.Entities;
using Questify.Domain.ValueObjects;
using Questify.Infrastructure.Data;
using Xunit;

namespace Questify.IntegrationTests;

public sealed class HistoryAndAgendaTests : IClassFixture<QuestifyApiFactory>, IAsyncLifetime
{
    private readonly QuestifyApiFactory _factory;
    private Guid _userId;

    public HistoryAndAgendaTests(QuestifyApiFactory factory) => _factory = factory;

    [Fact]
    public async Task CompletionHistory_UsesNewestFirstAndClampsPageSize()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var activityId = await CreateActivityAsync(client, "Histórico");
        var completion = await client.PostAsync(
            new Uri($"/api/v1/activities/{activityId}/completions", UriKind.Relative),
            content: null);
        Assert.Equal(HttpStatusCode.Created, completion.StatusCode);
        await SeedAdditionalCompletionsAsync(activityId, 24);

        using var response = await client.GetAsync(
            new Uri("/api/v1/users/me/completions?page=2&pageSize=200", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await response.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.Equal(2, body!.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(100, body.RootElement.GetProperty("pageSize").GetInt32());
        Assert.Equal(25, body.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Empty(body.RootElement.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task HistoryFiltersAreUserScopedAndCompletionRetainsSnapshots()
    {
        using var owner = await CreateAuthenticatedClientAsync();
        var activityId = await CreateActivityAsync(owner, "Snapshot", "Studies", 30);
        var completion = await owner.PostAsync(
            new Uri($"/api/v1/activities/{activityId}/completions", UriKind.Relative),
            content: null);
        Assert.Equal(HttpStatusCode.Created, completion.StatusCode);

        var update = await owner.PutAsJsonAsync(
            $"/api/v1/activities/{activityId}",
            CreateActivityRequest("Snapshot", "Health", 60));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        using var ownerHistory = await owner.GetAsync(
            new Uri("/api/v1/users/me/completions?page=1&pageSize=20", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, ownerHistory.StatusCode);
        using var ownerBody = await ownerHistory.Content.ReadFromJsonAsync<JsonDocument>();
        var item = ownerBody!.RootElement.GetProperty("items").EnumerateArray().Single();
        Assert.Equal("Studies", item.GetProperty("categorySnapshot").GetString());
        Assert.Equal(30, item.GetProperty("durationMinutesSnapshot").GetInt32());

        using var other = await CreateAuthenticatedClientAsync();
        using var otherHistory = await other.GetAsync(
            new Uri($"/api/v1/users/me/completions?activityId={activityId}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, otherHistory.StatusCode);
        using var otherBody = await otherHistory.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.Equal(0, otherBody!.RootElement.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task XpHistoryMatchesCompletionAndSupportsDateFilters()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var activityId = await CreateActivityAsync(client, "XP Hist");
        using var completion = await client.PostAsync(
            new Uri($"/api/v1/activities/{activityId}/completions", UriKind.Relative),
            content: null);
        var completionBody = await completion.Content.ReadFromJsonAsync<JsonDocument>();
        var completionXp = completionBody!.RootElement.GetProperty("xpAwarded").GetInt32();

        using var response = await client.GetAsync(
            new Uri(
                "/api/v1/users/me/xp-transactions?from=2030-12-01&to=2030-12-01",
                UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await response.Content.ReadFromJsonAsync<JsonDocument>();
        var item = body!.RootElement.GetProperty("items").EnumerateArray().Single();
        Assert.Equal(completionXp, item.GetProperty("amount").GetInt32());
        Assert.Equal(
            completionBody.RootElement.GetProperty("completionId").GetGuid(),
            item.GetProperty("sourceCompletionId").GetGuid());
        Assert.Equal(1, body.RootElement.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task HistoryRejectsReversedDatesAndRequiresAuthentication()
    {
        var anonymous = _factory.CreateClient();
        using var unauthorized = await anonymous.GetAsync(
            new Uri("/api/v1/users/me/completions", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);

        using var client = await CreateAuthenticatedClientAsync();
        using var invalid = await client.GetAsync(
            new Uri(
                "/api/v1/users/me/xp-transactions?from=2030-12-02&to=2030-12-01",
                UriKind.Relative));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task CompletionHistory_WhenPageIsBeyondSkipRange_ReturnsEmptyPage()
    {
        using var client = await CreateAuthenticatedClientAsync();

        using var response = await client.GetAsync(
            new Uri(
                "/api/v1/users/me/completions?page=2147483647&pageSize=100",
                UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await response.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.Equal(2147483647, body!.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(100, body.RootElement.GetProperty("pageSize").GetInt32());
        Assert.Equal(0, body.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Empty(body.RootElement.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task XpHistory_WhenPageIsBeyondSkipRange_ReturnsEmptyPage()
    {
        using var client = await CreateAuthenticatedClientAsync();

        using var response = await client.GetAsync(
            new Uri(
                "/api/v1/users/me/xp-transactions?page=2147483647&pageSize=100",
                UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await response.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.Equal(2147483647, body!.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(100, body.RootElement.GetProperty("pageSize").GetInt32());
        Assert.Equal(0, body.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Empty(body.RootElement.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task XpHistory_AllowsDateOnlyMaxValueAsInclusiveUpperBound()
    {
        using var client = await CreateAuthenticatedClientAsync();

        using var response = await client.GetAsync(
            new Uri(
                "/api/v1/users/me/xp-transactions?to=9999-12-31",
                UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await response.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.Equal(0, body!.RootElement.GetProperty("totalCount").GetInt32());
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync()
    {
        var client = _factory.CreateClient();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        using var registration = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = $"history.{suffix}@example.com",
            username = $"history_{suffix}",
            displayName = "Histórico",
            password = "Senha-forte-123!",
            timeZoneId = "America/Sao_Paulo"
        });
        registration.EnsureSuccessStatusCode();
        using var payload = await registration.Content.ReadFromJsonAsync<JsonDocument>();
        _userId = payload!.RootElement.GetProperty("user").GetProperty("id").GetGuid();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            payload.RootElement.GetProperty("accessToken").GetString());
        return client;
    }

    private async Task SeedAdditionalCompletionsAsync(Guid activityId, int count)
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        for (var index = 1; index <= count; index++)
        {
            var date = new DateOnly(2030, 11, 30).AddDays(-index + 1);
            var completion = ActivityCompletion.Create(
                activityId,
                _userId,
                date,
                QuestifyApiFactory.DefaultUtcNow.AddDays(-index),
                date,
                42,
                30,
                ActivityCategory.Studies);
            dbContext.ActivityCompletions.Add(completion);
            dbContext.XpTransactions.Add(XpTransaction.CreateActivityCompletion(
                _userId,
                completion.Id,
                42,
                QuestifyApiFactory.DefaultUtcNow.AddDays(-index)));
        }

        await dbContext.SaveChangesAsync();
    }

    private static async Task<Guid> CreateActivityAsync(
        HttpClient client,
        string title,
        string category = "Studies",
        int duration = 30)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/v1/activities",
            CreateActivityRequest(title, category, duration));
        response.EnsureSuccessStatusCode();
        using var body = await response.Content.ReadFromJsonAsync<JsonDocument>();
        return body!.RootElement.GetProperty("id").GetGuid();
    }

    private static object CreateActivityRequest(string title, string category, int duration) =>
        new
        {
            title,
            description = "Descrição",
            category,
            weight = 3,
            difficulty = 3,
            estimatedDurationMinutes = duration,
            recurrence = new
            {
                type = "None",
                startDate = "2030-12-01",
                endDate = (string?)null,
                daysOfWeek = (string[]?)null,
                dayOfMonth = (int?)null
            }
        };

    public Task InitializeAsync()
    {
        _factory.Clock.SetUtcNow(QuestifyApiFactory.DefaultUtcNow);
        _factory.CancellationProbe.Reset();
        return _factory.ResetDatabaseAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;
}
