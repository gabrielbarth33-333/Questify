using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Questify.API.Contracts.Activities;
using Questify.Application.Abstractions;
using Questify.Domain.Entities;
using Questify.Domain.ValueObjects;
using Questify.Infrastructure.Data;
using Questify.Infrastructure.Authentication;
using Questify.Infrastructure.Repositories;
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
    public async Task LockedActivityRead_RefreshesTrackedActivityAfterConcurrentArchive()
    {
        using var owner = await CreateAuthenticatedClientWithActivityAsync();
        using var firstScope = _factory.Services.CreateScope();
        var firstDbContext = firstScope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        var trackedActivity = await firstDbContext.Activities
            .SingleAsync(activity => activity.Id == _activityId);
        Assert.Equal(ActivityStatus.Active, trackedActivity.Status);

        using var secondScope = _factory.Services.CreateScope();
        var secondDbContext = secondScope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        var activityToArchive = await secondDbContext.Activities
            .SingleAsync(activity => activity.Id == _activityId);
        activityToArchive.Archive(_factory.Clock.GetUtcNow());
        await secondDbContext.SaveChangesAsync();

        await using var transaction = await firstDbContext.Database.BeginTransactionAsync();
        var repository = new ActivityRepository(firstDbContext);
        var lockedActivity = await repository.FindOwnedByIdForUpdateAsync(
            trackedActivity.OwnerUserId!.Value,
            trackedActivity.Id,
            CancellationToken.None);

        Assert.NotNull(lockedActivity);
        Assert.Equal(ActivityStatus.Archived, lockedActivity.Status);
        await transaction.RollbackAsync();
    }

    [Fact]
    public async Task Complete_ForeignActivity_ReturnsNotFound()
    {
        using var owner = await CreateAuthenticatedClientAsync();
        var activityId = await CreateActivityAsync(owner);
        using var foreign = await CreateDirectlyAuthenticatedClientAsync();

        var response = await foreign.PostAsync(
            new Uri($"/api/v1/activities/{activityId}/completions", UriKind.Relative),
            content: null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not_found", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task Complete_UnknownActivity_ReturnsNotFound()
    {
        using var client = await CreateDirectlyAuthenticatedClientAsync();

        var response = await client.PostAsync(
            new Uri($"/api/v1/activities/{Guid.NewGuid()}/completions", UriKind.Relative),
            content: null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not_found", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task Complete_WhenOccurrenceIsUnavailable_ReturnsUnprocessableEntity()
    {
        using var client = await CreateAuthenticatedClientAsync();
        _activityId = await CreateActivityAsync(client, LocalDate.AddDays(1));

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
                LocalDate,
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
    public async Task Complete_ProgressEndpointTotalXpMatchesLedgerAfterSequence()
    {
        using var client = await CreateDirectlyAuthenticatedClientAsync();
        var activityIds = new[]
        {
            await CreateActivityAsync(client, LocalDate, weight: 2, difficulty: 2),
            await CreateActivityAsync(client, LocalDate, weight: 4, difficulty: 4),
            await CreateActivityAsync(client, LocalDate, weight: 5, difficulty: 5)
        };

        foreach (var activityId in activityIds)
        {
            _activityId = activityId;
            using var response = await CompleteAsync(client);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        var userId = await dbContext.Activities
            .Where(activity => activity.Id == activityIds[0])
            .Select(activity => activity.OwnerUserId)
            .SingleAsync();
        var ledgerTotal = await dbContext.XpTransactions
            .Where(transaction => transaction.UserId == userId)
            .Select(transaction => (long)transaction.Amount)
            .SumAsync();

        using var progressResponse = await client.GetAsync(
            new Uri("/api/v1/users/me/progress", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, progressResponse.StatusCode);
        using var progressBody = await progressResponse.Content.ReadFromJsonAsync<JsonDocument>();
        var progressTotal = progressBody!.RootElement.GetProperty("totalXp").GetInt64();

        Assert.Equal(ledgerTotal, progressTotal);
    }

    [Fact]
    public async Task Occurrences_ReturnCompletedStatusAndRejectInvalidRanges()
    {
        using var client = await CreateAuthenticatedClientWithActivityAsync();
        var today = LocalDate;

        var completion = await CompleteAsync(client);
        Assert.Equal(HttpStatusCode.Created, completion.StatusCode);
        var completionsBeforeRead = await CountCompletionsAsync();

        var occurrences = await client.GetAsync(new Uri(
            $"/api/v1/activities/{_activityId}/occurrences?from={today:yyyy-MM-dd}&to={today:yyyy-MM-dd}",
            UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, occurrences.StatusCode);
        var items = await occurrences.Content.ReadFromJsonAsync<OccurrenceResponse[]>();
        Assert.Contains(items!, item => item.Date == today && item.IsCompleted);
        Assert.Equal(completionsBeforeRead, await CountCompletionsAsync());

        var malformed = await client.GetAsync(new Uri(
            $"/api/v1/activities/{_activityId}/occurrences?from=not-a-date&to={today:yyyy-MM-dd}",
            UriKind.Relative));
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.Equal("invalid_date", await ReadProblemCodeAsync(malformed));

        var inverted = await client.GetAsync(new Uri(
            $"/api/v1/activities/{_activityId}/occurrences?from={today.AddDays(1):yyyy-MM-dd}&to={today:yyyy-MM-dd}",
            UriKind.Relative));
        Assert.Equal(HttpStatusCode.BadRequest, inverted.StatusCode);
        Assert.Equal("invalid_occurrence_interval", await ReadProblemCodeAsync(inverted));

        var tooLarge = await client.GetAsync(new Uri(
            $"/api/v1/activities/{_activityId}/occurrences?from={today:yyyy-MM-dd}&to={today.AddDays(32):yyyy-MM-dd}",
            UriKind.Relative));
        Assert.Equal(HttpStatusCode.BadRequest, tooLarge.StatusCode);
        Assert.Equal("invalid_occurrence_interval", await ReadProblemCodeAsync(tooLarge));
    }

    [Fact]
    public async Task Occurrences_WhenNoOccurrenceExists_ReturnsEmptyList()
    {
        using var client = await CreateDirectlyAuthenticatedClientAsync();
        var tomorrow = LocalDate.AddDays(1);
        _activityId = await CreateActivityAsync(client, tomorrow);

        var response = await client.GetAsync(new Uri(
            $"/api/v1/activities/{_activityId}/occurrences?from={LocalDate:yyyy-MM-dd}&to={LocalDate:yyyy-MM-dd}",
            UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var items = await response.Content.ReadFromJsonAsync<OccurrenceResponse[]>();
        Assert.Empty(items!);
    }

    [Fact]
    public async Task Occurrences_WhenActivityIsMissing_ReturnsNotFound()
    {
        using var client = await CreateDirectlyAuthenticatedClientAsync();

        var response = await client.GetAsync(new Uri(
            $"/api/v1/activities/{Guid.NewGuid()}/occurrences?from={LocalDate:yyyy-MM-dd}&to={LocalDate:yyyy-MM-dd}",
            UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not_found", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task Complete_AtLocalMidnight_UsesTheNewLocalDate()
    {
        using var client = await CreateAuthenticatedClientAsync();
        _activityId = await CreateActivityAsync(
            client,
            LocalDate,
            recurrenceType: "Daily");

        _factory.Clock.SetUtcNow(QuestifyApiFactory.DefaultUtcNow.AddHours(5));
        var expectedLocalDate = LocalDate;

        var response = await CompleteAsync(client);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<CompletionResponse>();
        Assert.Equal(expectedLocalDate, body?.OccurrenceDate);
    }

    [Fact]
    public async Task Complete_PropagatesRequestCancellationToken()
    {
        using var client = await CreateAuthenticatedClientWithActivityAsync();
        _factory.CancellationProbe.BlockUntilCancellation = true;
        using var cancellation = new CancellationTokenSource();
        var token = client.DefaultRequestHeaders.Authorization!.Parameter!;
        var requestTask = _factory.Server.SendAsync(context =>
        {
            context.Request.Method = HttpMethods.Post;
            context.Request.Path = $"/api/v1/activities/{_activityId}/completions";
            context.Request.Headers.Authorization = $"Bearer {token}";
        }, cancellation.Token);
        await _factory.CancellationProbe.WaitUntilObservedAsync();

        await cancellation.CancelAsync();

        await requestTask;
        Assert.True(_factory.CancellationProbe.CancellationWasObserved);
    }

    private Guid _activityId;

    private DateOnly LocalDate =>
        DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTimeBySystemTimeZoneId(
                _factory.Clock.GetUtcNow(),
                UserTimeZoneId).DateTime);

    private const string UserTimeZoneId = "America/Sao_Paulo";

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

    private async Task<HttpClient> CreateDirectlyAuthenticatedClientAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var user = User.Create(
            $"foreign.{suffix}@example.com",
            $"foreign_{suffix}",
            "Estrangeiro",
            "unused-password-hash",
            UserTimeZoneId,
            _factory.Clock.GetUtcNow());
        dbContext.Users.Add(user);
        dbContext.UserProgresses.Add(UserProgress.Create(user.Id, _factory.Clock.GetUtcNow()));
        await dbContext.SaveChangesAsync();

        var token = scope.ServiceProvider
            .GetRequiredService<ITokenService>()
            .CreateToken(user)
            .AccessToken;
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<HttpClient> CreateAuthenticatedClientWithActivityAsync()
    {
        var client = await CreateAuthenticatedClientAsync();
        _activityId = await CreateActivityAsync(client);
        return client;
    }

    private async Task<Guid> CreateActivityAsync(
        HttpClient client,
        DateOnly? startDate = null,
        int weight = 3,
        int difficulty = 3,
        string recurrenceType = "None")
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
                type = recurrenceType,
                startDate = startDate ?? LocalDate,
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

    private async Task<int> CountCompletionsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        return await dbContext.ActivityCompletions.CountAsync();
    }

    private static async Task<string?> ReadProblemCodeAsync(HttpResponseMessage response)
    {
        using var payload = await response.Content.ReadFromJsonAsync<JsonDocument>();
        return payload!.RootElement.GetProperty("code").GetString();
    }

    public Task InitializeAsync()
    {
        _factory.Clock.SetUtcNow(QuestifyApiFactory.DefaultUtcNow);
        _factory.CancellationProbe.Reset();
        return _factory.ResetDatabaseAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;
}

internal sealed class CancellationObservingCompletionRepository(
    ICompletionRepository inner,
    QuestifyApiFactory.CancellationProbeState probe) : ICompletionRepository
{
    public Task AddAsync(ActivityCompletion completion, CancellationToken cancellationToken) =>
        inner.AddAsync(completion, cancellationToken);

    public async Task<ActivityCompletion?> GetByOccurrenceAsync(
        Guid activityId,
        Guid userId,
        DateOnly occurrenceDate,
        CancellationToken cancellationToken)
    {
        probe.Observe(cancellationToken);
        if (probe.BlockUntilCancellation)
        {
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                probe.MarkCancellationObserved();
                throw;
            }
        }

        return await inner.GetByOccurrenceAsync(
            activityId,
            userId,
            occurrenceDate,
            cancellationToken);
    }

    public Task<bool> ExistsAsync(
        Guid activityId,
        Guid userId,
        DateOnly occurrenceDate,
        CancellationToken cancellationToken) =>
        inner.ExistsAsync(activityId, userId, occurrenceDate, cancellationToken);

    public Task<int> SumXpAwardedOnLocalDateAsync(
        Guid userId,
        DateOnly localDate,
        CancellationToken cancellationToken) =>
        inner.SumXpAwardedOnLocalDateAsync(userId, localDate, cancellationToken);

    public Task<int> CountAsync(
        CompletionHistoryFilter filter,
        CancellationToken cancellationToken) =>
        inner.CountAsync(filter, cancellationToken);

    public Task<IReadOnlyList<ActivityCompletion>> ListAsync(
        CompletionHistoryFilter filter,
        CancellationToken cancellationToken) =>
        inner.ListAsync(filter, cancellationToken);
}
