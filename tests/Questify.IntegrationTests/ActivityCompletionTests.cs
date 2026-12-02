using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Questify.API.Contracts.Activities;
using Questify.Infrastructure.Data;
using Xunit;

namespace Questify.IntegrationTests;

public sealed class ActivityCompletionTests : IClassFixture<QuestifyApiFactory>, IAsyncLifetime
{
    private readonly QuestifyApiFactory _factory;

    public ActivityCompletionTests(QuestifyApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Complete_ReturnsCreatedAndUpdatesProgress()
    {
        using var client = await CreateAuthenticatedClientWithActivityAsync();

        var response = await client.PostAsync(
            new Uri($"/api/v1/activities/{_activityId}/completions", UriKind.Relative),
            content: null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<CompletionResponse>();
        Assert.NotNull(body);
        Assert.True(body!.XpAwarded > 0);
    }

    [Fact]
    public async Task Complete_SequentialDuplicate_ReturnsConflict()
    {
        using var client = await CreateAuthenticatedClientWithActivityAsync();

        var first = await CompleteAsync(client);
        var second = await CompleteAsync(client);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("occurrence_already_completed", await ReadProblemCodeAsync(second));
    }

    [Fact]
    public async Task Complete_ConcurrentRequests_PersistOneCompletionAndOneXpTransaction()
    {
        using var client = await CreateAuthenticatedClientWithActivityAsync();

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 20).Select(_ => CompleteAsync(client)));

        Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.Created));
        Assert.All(
            responses.Where(response => response.StatusCode != HttpStatusCode.Created),
            response => Assert.Equal(HttpStatusCode.Conflict, response.StatusCode));

        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        Assert.Equal(1, await dbContext.ActivityCompletions.CountAsync());
        Assert.Equal(1, await dbContext.XpTransactions.CountAsync());
    }

    [Fact]
    public async Task Complete_ArchivedActivity_ReturnsConflict()
    {
        using var client = await CreateAuthenticatedClientWithActivityAsync();

        var archive = await client.PostAsync(
            new Uri($"/api/v1/activities/{_activityId}/archive", UriKind.Relative),
            content: null);
        Assert.Equal(HttpStatusCode.NoContent, archive.StatusCode);

        var response = await CompleteAsync(client);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("activity_archived", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task Complete_ForeignActivity_ReturnsNotFound()
    {
        using var owner = await CreateAuthenticatedClientAsync();
        var activityId = await CreateActivityAsync(owner);
        using var foreign = await CreateAuthenticatedClientAsync();

        var response = await foreign.PostAsync(
            new Uri($"/api/v1/activities/{activityId}/completions", UriKind.Relative),
            content: null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not_found", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task Complete_WhenOccurrenceIsUnavailable_ReturnsUnprocessableEntity()
    {
        using var client = await CreateAuthenticatedClientAsync();
        _activityId = await CreateActivityAsync(client, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1));

        var response = await CompleteAsync(client);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("occurrence_not_available", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task Complete_WhenDailyCapIsReached_ReturnsZeroXp()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var activityIds = new List<Guid>();
        for (var index = 0; index < 6; index++)
        {
            activityIds.Add(await CreateActivityAsync(
                client,
                DateOnly.FromDateTime(DateTime.UtcNow),
                weight: 5,
                difficulty: 5));
        }

        var responses = new List<CompletionResponse>();
        foreach (var activityId in activityIds)
        {
            _activityId = activityId;
            using var response = await CompleteAsync(client);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            responses.Add((await response.Content.ReadFromJsonAsync<CompletionResponse>())!);
        }

        Assert.Contains(responses, response => response.XpAwarded == 0);
    }

    [Fact]
    public async Task Occurrences_ReturnCompletedStatusAndRejectInvalidRanges()
    {
        using var client = await CreateAuthenticatedClientWithActivityAsync();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var completion = await CompleteAsync(client);
        Assert.Equal(HttpStatusCode.Created, completion.StatusCode);

        var occurrences = await client.GetAsync(new Uri(
            $"/api/v1/activities/{_activityId}/occurrences?from={today:yyyy-MM-dd}&to={today:yyyy-MM-dd}",
            UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, occurrences.StatusCode);
        var items = await occurrences.Content.ReadFromJsonAsync<OccurrenceResponse[]>();
        Assert.Contains(items!, item => item.Date == today && item.IsCompleted);

        var malformed = await client.GetAsync(new Uri(
            $"/api/v1/activities/{_activityId}/occurrences?from=not-a-date&to={today:yyyy-MM-dd}",
            UriKind.Relative));
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);

        var tooLarge = await client.GetAsync(new Uri(
            $"/api/v1/activities/{_activityId}/occurrences?from={today:yyyy-MM-dd}&to={today.AddDays(32):yyyy-MM-dd}",
            UriKind.Relative));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooLarge.StatusCode);
    }

    private Guid _activityId;

    private async Task<HttpClient> CreateAuthenticatedClientAsync()
    {
        var client = _factory.CreateClient();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var registration = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = $"completion.{suffix}@example.com",
            username = $"completion_{suffix}",
            displayName = "Conclusão",
            password = "Senha-forte-123!",
            timeZoneId = "America/Sao_Paulo"
        });
        registration.EnsureSuccessStatusCode();
        using var payload = await registration.Content.ReadFromJsonAsync<JsonDocument>();
        var token = payload!.RootElement.GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<HttpClient> CreateAuthenticatedClientWithActivityAsync()
    {
        var client = await CreateAuthenticatedClientAsync();
        _activityId = await CreateActivityAsync(client);
        return client;
    }

    private static async Task<Guid> CreateActivityAsync(
        HttpClient client,
        DateOnly? startDate = null,
        int weight = 3,
        int difficulty = 3)
    {
        var activity = await client.PostAsJsonAsync("/api/v1/activities", new
        {
            title = $"Concluir tarefa {Guid.NewGuid():N}",
            description = "Descrição",
            category = "Studies",
            weight,
            difficulty,
            estimatedDurationMinutes = 30,
            recurrence = new
            {
                type = "None",
                startDate = startDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
                endDate = (DateOnly?)null,
                daysOfWeek = (DayOfWeek[]?)null,
                dayOfMonth = (int?)null
            }
        });
        activity.EnsureSuccessStatusCode();
        using var activityPayload = await activity.Content.ReadFromJsonAsync<JsonDocument>();
        return activityPayload!.RootElement.GetProperty("id").GetGuid();
    }

    private Task<HttpResponseMessage> CompleteAsync(HttpClient client) =>
        client.PostAsync(
            new Uri($"/api/v1/activities/{_activityId}/completions", UriKind.Relative),
            content: null);

    private static async Task<string?> ReadProblemCodeAsync(HttpResponseMessage response)
    {
        using var payload = await response.Content.ReadFromJsonAsync<JsonDocument>();
        return payload!.RootElement.GetProperty("code").GetString();
    }

    public Task InitializeAsync() => _factory.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;
}
