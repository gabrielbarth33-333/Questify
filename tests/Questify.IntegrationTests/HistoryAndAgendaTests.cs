using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Globalization;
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
    public async Task CompletionHistory_UsesLocalDateWhenUtcDateHasRolledOver()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var activityId = await CreateActivityAsync(client, "Histórico local");
        _factory.Clock.SetUtcNow(new DateTimeOffset(
            2030,
            12,
            2,
            2,
            30,
            0,
            TimeSpan.Zero));

        using var completion = await client.PostAsync(
            new Uri($"/api/v1/activities/{activityId}/completions", UriKind.Relative),
            content: null);
        Assert.Equal(HttpStatusCode.Created, completion.StatusCode);

        using var localDateHistory = await client.GetAsync(
            new Uri(
                "/api/v1/users/me/completions?from=2030-12-01&to=2030-12-01",
                UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, localDateHistory.StatusCode);
        using var localDateBody =
            await localDateHistory.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.Equal(1, localDateBody!.RootElement.GetProperty("totalCount").GetInt32());

        using var utcDateHistory = await client.GetAsync(
            new Uri(
                "/api/v1/users/me/completions?from=2030-12-02&to=2030-12-02",
                UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, utcDateHistory.StatusCode);
        using var utcDateBody =
            await utcDateHistory.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.Equal(0, utcDateBody!.RootElement.GetProperty("totalCount").GetInt32());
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

    [Fact]
    public async Task Agenda_ProjectsStatusesAndFiltersActivities()
    {
        using var owner = await CreateAuthenticatedClientAsync();
        var recurringId = await CreateActivityAsync(
            owner,
            "Agenda diária",
            recurrenceType: "Daily");
        var overdueUniqueId = await CreateActivityAsync(owner, "Única atrasada");
        var archivedId = await CreateActivityAsync(
            owner,
            "Arquivada",
            recurrenceType: "Daily");
        using var archive = await owner.PostAsync(
            new Uri($"/api/v1/activities/{archivedId}/archive", UriKind.Relative),
            content: null);
        Assert.Equal(HttpStatusCode.NoContent, archive.StatusCode);

        using var defaultResponse = await owner.GetAsync(
            new Uri("/api/v1/users/me/agenda", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, defaultResponse.StatusCode);
        using var defaultBody = await defaultResponse.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.Equal(
            7,
            defaultBody!.RootElement.EnumerateArray()
                .Select(item => item.GetProperty("occurrenceDate").GetDateTime().Date)
                .Distinct()
                .Count());

        using var maximumResponse = await owner.GetAsync(
            new Uri(
                "/api/v1/users/me/agenda?from=2030-12-01&to=2031-01-01",
                UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, maximumResponse.StatusCode);

        using var overMaximumResponse = await owner.GetAsync(
            new Uri(
                "/api/v1/users/me/agenda?from=2030-12-01&to=2031-01-02",
                UriKind.Relative));
        Assert.Equal(HttpStatusCode.BadRequest, overMaximumResponse.StatusCode);

        using var invalidResponse = await owner.GetAsync(
            new Uri(
                "/api/v1/users/me/agenda?from=2030-12-02&to=2030-12-01",
                UriKind.Relative));
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);

        _factory.Clock.SetUtcNow(QuestifyApiFactory.DefaultUtcNow.AddDays(1));
        using var overdueResponse = await owner.GetAsync(
            new Uri(
                "/api/v1/users/me/agenda?from=2030-12-02&to=2030-12-02",
                UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, overdueResponse.StatusCode);
        using var overdueBody = await overdueResponse.Content.ReadFromJsonAsync<JsonDocument>();
        var overdueItem = overdueBody!.RootElement.EnumerateArray()
            .Single(item => item.GetProperty("title").GetString() == "Única atrasada");
        Assert.Equal("Pending", overdueItem.GetProperty("status").GetString());

        using var overdueCompletion = await owner.PostAsync(
            new Uri($"/api/v1/activities/{overdueUniqueId}/completions", UriKind.Relative),
            content: null);
        Assert.Equal(HttpStatusCode.Created, overdueCompletion.StatusCode);
        using var completedOverdueResponse = await owner.GetAsync(
            new Uri(
                "/api/v1/users/me/agenda?from=2030-12-02&to=2030-12-02",
                UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, completedOverdueResponse.StatusCode);
        using var completedOverdueBody =
            await completedOverdueResponse.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.DoesNotContain(
            completedOverdueBody!.RootElement.EnumerateArray(),
            item => item.GetProperty("title").GetString() == "Única atrasada");

        await CreateActivityAsync(owner, "Única hoje");
        using var completion = await owner.PostAsync(
            new Uri($"/api/v1/activities/{recurringId}/completions", UriKind.Relative),
            content: null);
        Assert.Equal(HttpStatusCode.Created, completion.StatusCode);

        using var foreign = await CreateAuthenticatedClientAsync();
        await CreateActivityAsync(foreign, "Estrangeira", recurrenceType: "Daily");

        using var response = await owner.GetAsync(
            new Uri(
                "/api/v1/users/me/agenda?from=2030-12-01&to=2030-12-03",
                UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await response.Content.ReadFromJsonAsync<JsonDocument>();
        var items = body!.RootElement.EnumerateArray()
            .Where(item => item.GetProperty("title").GetString() == "Agenda diária")
            .ToArray();

        Assert.Equal(3, items.Length);
        Assert.Equal(
            ["Missed", "Completed", "Upcoming"],
            items.Select(item => item.GetProperty("status").GetString()));
        var unique = body.RootElement.EnumerateArray()
            .Single(item => item.GetProperty("title").GetString() == "Única hoje");
        Assert.Equal("Pending", unique.GetProperty("status").GetString());
        Assert.Equal("2030-12-02", unique.GetProperty("occurrenceDate").GetString());
        Assert.DoesNotContain(
            body.RootElement.EnumerateArray(),
            item => item.GetProperty("title").GetString() is "Arquivada" or "Estrangeira");

        var anonymous = _factory.CreateClient();
        using var unauthorized = await anonymous.GetAsync(
            new Uri("/api/v1/users/me/agenda", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
    }

    [Fact]
    public async Task Agenda_CombinesPersonalAndGroupActivitiesWithMemberLocalDateAndCompletionStatus()
    {
        using var leader = await CreateAuthenticatedClientAsync();
        using var groupResponse = await leader.PostAsJsonAsync(
            "/api/v1/groups",
            new { name = "Agenda integrada", description = (string?)null, timeZoneId = "UTC" });
        groupResponse.EnsureSuccessStatusCode();
        using var groupBody = await groupResponse.Content.ReadFromJsonAsync<JsonDocument>();
        var groupId = groupBody!.RootElement.GetProperty("id").GetGuid();

        var member = await RegisterGroupMemberAsync("Asia/Tokyo");
        using var invitation = await leader.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/invitations",
            new { usernameOrEmail = member.Username });
        Assert.Equal(HttpStatusCode.NoContent, invitation.StatusCode);
        using var invitations = await member.Client.GetAsync(
            new Uri("/api/v1/users/me/invitations", UriKind.Relative));
        using var invitationsBody =
            await invitations.Content.ReadFromJsonAsync<JsonDocument>();
        var invitationId = invitationsBody!.RootElement.EnumerateArray()
            .Single()
            .GetProperty("id")
            .GetGuid();
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await member.Client.PostAsync(
                new Uri($"/api/v1/users/me/invitations/{invitationId}/accept",
                    UriKind.Relative),
                null)).StatusCode);

        var personalActivityId = await CreateActivityAsync(
            member.Client,
            "Agenda pessoal",
            recurrenceType: "Daily");
        using var groupActivityResponse = await leader.PostAsJsonAsync(
            $"/api/v1/groups/{groupId}/activities",
            new
            {
                title = "Agenda do grupo",
                description = "Descrição",
                category = "Studies",
                weight = 3,
                difficulty = 3,
                estimatedDurationMinutes = 30,
                recurrence = new
                {
                    type = "Daily",
                    startDate = "2030-12-01"
                }
            });
        groupActivityResponse.EnsureSuccessStatusCode();
        using var groupActivityBody =
            await groupActivityResponse.Content.ReadFromJsonAsync<JsonDocument>();
        var groupActivityId = groupActivityBody!.RootElement.GetProperty("id").GetGuid();

        async Task<JsonDocument> ReadAgendaAsync()
        {
            using var response = await member.Client.GetAsync(
                new Uri(
                    "/api/v1/users/me/agenda?from=2030-12-02&to=2030-12-02",
                    UriKind.Relative));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonDocument>())!;
        }

        using var initialAgenda = await ReadAgendaAsync();
        var personalItem = initialAgenda.RootElement.EnumerateArray()
            .Single(item => item.GetProperty("activityId").GetGuid() == personalActivityId);
        var groupItem = initialAgenda.RootElement.EnumerateArray()
            .Single(item => item.GetProperty("activityId").GetGuid() == groupActivityId);
        Assert.Equal("Personal", personalItem.GetProperty("scope").GetString());
        Assert.Equal("2030-12-02", personalItem.GetProperty("occurrenceDate").GetString());
        Assert.Equal("Group", groupItem.GetProperty("scope").GetString());
        Assert.Equal(groupId, groupItem.GetProperty("groupId").GetGuid());
        Assert.Equal("2030-12-02", groupItem.GetProperty("occurrenceDate").GetString());
        Assert.Equal("Pending", groupItem.GetProperty("status").GetString());

        using var completion = await member.Client.PostAsync(
            new Uri($"/api/v1/activities/{groupActivityId}/completions", UriKind.Relative),
            null);
        Assert.Equal(HttpStatusCode.Created, completion.StatusCode);

        using var completedAgenda = await ReadAgendaAsync();
        var completedGroupItem = completedAgenda.RootElement.EnumerateArray()
            .Single(item => item.GetProperty("activityId").GetGuid() == groupActivityId);
        Assert.Equal("Completed", completedGroupItem.GetProperty("status").GetString());

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await leader.PostAsync(
                new Uri($"/api/v1/groups/{groupId}/archive", UriKind.Relative),
                null)).StatusCode);
        using var archivedAgenda = await ReadAgendaAsync();
        Assert.DoesNotContain(
            archivedAgenda.RootElement.EnumerateArray(),
            item => item.GetProperty("activityId").GetGuid() == groupActivityId);
        Assert.Contains(
            archivedAgenda.RootElement.EnumerateArray(),
            item => item.GetProperty("activityId").GetGuid() == personalActivityId);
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

    private async Task<(HttpClient Client, Guid UserId, string Username)> RegisterGroupMemberAsync(
        string timeZoneId)
    {
        var client = _factory.CreateClient();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        using var registration = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = $"agenda.member.{suffix}@example.com",
            username = $"agenda_member_{suffix}",
            displayName = "Membro da agenda",
            password = "Senha-forte-123!",
            timeZoneId
        });
        registration.EnsureSuccessStatusCode();
        using var payload = await registration.Content.ReadFromJsonAsync<JsonDocument>();
        var user = payload!.RootElement.GetProperty("user");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", payload.RootElement.GetProperty("accessToken").GetString());
        return (
            client,
            user.GetProperty("id").GetGuid(),
            user.GetProperty("username").GetString()!);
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

    private async Task<Guid> CreateActivityAsync(
        HttpClient client,
        string title,
        string category = "Studies",
        int duration = 30,
        string recurrenceType = "None")
    {
        using var response = await client.PostAsJsonAsync(
            "/api/v1/activities",
            CreateActivityRequest(
                title,
                category,
                duration,
                recurrenceType,
                DateOnly.FromDateTime(_factory.Clock.GetUtcNow().UtcDateTime)));
        response.EnsureSuccessStatusCode();
        using var body = await response.Content.ReadFromJsonAsync<JsonDocument>();
        return body!.RootElement.GetProperty("id").GetGuid();
    }

    private static object CreateActivityRequest(
        string title,
        string category,
        int duration,
        string recurrenceType = "None",
        DateOnly? startDate = null) =>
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
                type = recurrenceType,
                startDate = (startDate ?? new DateOnly(2030, 12, 1))
                    .ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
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
