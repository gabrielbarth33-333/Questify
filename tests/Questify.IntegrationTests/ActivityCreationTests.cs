using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Questify.Infrastructure.Data;
using Xunit;

#pragma warning disable CA1034, CA1812, CA1819
namespace Questify.IntegrationTests;

public sealed class ActivityCreationTests : IClassFixture<QuestifyApiFactory>, IAsyncLifetime
{
    private readonly QuestifyApiFactory _factory;

    public ActivityCreationTests(QuestifyApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task CreateActivity_Returns201LocationAcceptedValuesEvaluationAndXp()
    {
        using var client = await CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/v1/activities", CreateRequest("Estudar C#"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var body = await response.Content.ReadFromJsonAsync<ActivityResponse>();
        Assert.NotNull(body);
        Assert.Equal($"/api/v1/activities/{body!.Id}", response.Headers.Location!.AbsolutePath);
        Assert.Equal("Estudar C#", body!.Title);
        Assert.NotNull(body.Evaluation);
        Assert.InRange(body.XpReward, 6, 100);
    }

    [Fact]
    public async Task CreateActivity_WithInvalidRequest_ReturnsBadRequest()
    {
        using var client = await CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/v1/activities", CreateRequest("x"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_error", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task CreateActivity_WithUnknownXpRewardField_ReturnsBadRequest()
    {
        using var client = await CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/v1/activities", new
        {
            title = "Campo extra",
            description = "Descrição",
            category = "Studies",
            weight = 3,
            difficulty = 3,
            estimatedDurationMinutes = 30,
            recurrence = new
            {
                type = "None",
                startDate = DateOnly.FromDateTime(_factory.Clock.GetUtcNow().UtcDateTime)
            },
            xpReward = 99
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_error", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task CreateActivity_WhenEvaluatorFails_ReturnsUnavailableAndDoesNotPersist()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var before = await CountActivitiesAsync();

        var response = await client.PostAsJsonAsync("/api/v1/activities", CreateRequest("[[falha]] tarefa"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("ai_evaluation_unavailable", await ReadProblemCodeAsync(response));
        Assert.Equal(before, await CountActivitiesAsync());
    }

    [Fact]
    public async Task CreateActivity_WhenEvaluatorAdjusts_ReturnsWasAdjusted()
    {
        using var client = await CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/v1/activities", CreateRequest("[[ajustar]] tarefa"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ActivityResponse>();
        Assert.True(body?.Evaluation?.WasAdjusted);
    }

    [Fact]
    public async Task CreateActivity_WithInvalidRecurrence_ReturnsUnprocessableEntity()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var request = CreateRequest("Recorrência inválida");
        request = request with
        {
            Recurrence = request.Recurrence with
            {
                Type = "Weekly",
                DaysOfWeek = []
            }
        };

        var response = await client.PostAsJsonAsync("/api/v1/activities", request);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("invalid_recurrence", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task CreateActivity_WhenActiveLimitIsReached_ReturnsUnprocessableEntity()
    {
        using var client = await CreateAuthenticatedClientAsync();
        await SeedActiveActivitiesAsync(100);

        var limited = await client.PostAsJsonAsync("/api/v1/activities", CreateRequest("Limite"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, limited.StatusCode);
        Assert.Equal("activity_limit_reached", await ReadProblemCodeAsync(limited));
    }

    [Fact]
    public async Task CreateActivity_WhenRateLimitIsExceeded_ReturnsRetryAfterAndProblemDetails()
    {
        using var client = await CreateAuthenticatedClientAsync();
        HttpResponseMessage? response = null;
        for (var index = 0; index < 21; index++)
        {
            response = await client.PostAsJsonAsync("/api/v1/activities", CreateRequest($"Rate {index}"));
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                break;
            }
        }

        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.TooManyRequests, response!.StatusCode);
        Assert.True(response.Headers.Contains("Retry-After"));
        Assert.Equal("rate_limit_exceeded", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task CreateActivity_WithoutAuthorization_ReturnsUnauthorized()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/activities", CreateRequest("Sem autenticação"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync()
    {
        var client = _factory.CreateClient();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var registration = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = $"activity.{suffix}@example.com",
            username = $"activity_{suffix}",
            displayName = "Atividade",
            password = "Senha-forte-123!",
            timeZoneId = "America/Sao_Paulo"
        });
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        using var payload = await registration.Content.ReadFromJsonAsync<JsonDocument>();
        var token = payload!.RootElement.GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<int> CountActivitiesAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<QuestifyDbContext>()
            .Activities.CountAsync();
    }

    private async Task SeedActiveActivitiesAsync(int count)
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        var ownerId = await dbContext.Users.Select(user => user.Id).SingleAsync();
        var today = DateOnly.FromDateTime(_factory.Clock.GetUtcNow().UtcDateTime);
        var now = _factory.Clock.GetUtcNow().UtcDateTime;
        for (var index = 0; index < count; index++)
        {
            await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "activities"
                    ("id", "owner_user_id", "created_by_user_id", "title", "description",
                     "category", "weight", "difficulty", "estimated_duration_minutes", "xp_reward",
                     "recurrence_type", "recurrence_start_date", "recurrence_end_date",
                     "recurrence_days_of_week", "recurrence_day_of_month", "status",
                     "created_at", "updated_at", "archived_at", "group_id")
                VALUES
                    ({Guid.NewGuid()}, {ownerId}, {ownerId}, {$"Atividade sem avaliador {index}"}, {null},
                     {"Studies"}, {3}, {3}, {30}, {10}, {"None"}, {today}, {null},
                     {0}, {null}, {"Active"}, {now}, {now}, {null}, {null});
                """);
        }
    }

    private ActivityRequest CreateRequest(string title) =>
        new(
            title,
            "Descrição",
            "Studies",
            3,
            3,
            30,
            new ActivityRecurrenceRequest(
                "None",
                DateOnly.FromDateTime(_factory.Clock.GetUtcNow().UtcDateTime),
                null,
                null,
                null));

    private static async Task<string?> ReadProblemCodeAsync(HttpResponseMessage response)
    {
        using var payload = await response.Content.ReadFromJsonAsync<JsonDocument>();
        return payload!.RootElement.GetProperty("code").GetString();
    }

    public Task InitializeAsync() => _factory.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private sealed record ActivityRequest(
        string Title,
        string Description,
        string Category,
        int Weight,
        int Difficulty,
        int EstimatedDurationMinutes,
        ActivityRecurrenceRequest Recurrence);

    public sealed record ActivityRecurrenceRequest(
        string Type,
        DateOnly StartDate,
        DateOnly? EndDate,
        DayOfWeek[]? DaysOfWeek,
        int? DayOfMonth);

    public sealed record ActivityResponse(
        Guid Id,
        string Title,
        string? Description,
        string Category,
        int Weight,
        int Difficulty,
        int? EstimatedDurationMinutes,
        int XpReward,
        ActivityRecurrenceRequest Recurrence,
        string Status,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        ActivityEvaluationResponse? Evaluation);

    public sealed record ActivityEvaluationResponse(
        int RequestedWeight,
        int RequestedDifficulty,
        int AcceptedWeight,
        int AcceptedDifficulty,
        bool WasAdjusted,
        string Justification,
        decimal? Confidence,
        string Provider,
        string ModelId,
        string CriteriaVersion,
        string InputHash,
        int XpRewardCalculated);
}
