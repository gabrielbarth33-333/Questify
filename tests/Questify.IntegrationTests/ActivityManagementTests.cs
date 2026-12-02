using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Globalization;
using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Questify.Application.Abstractions;
using Questify.Application.Exceptions;
using Questify.Infrastructure.Data;
using Xunit;

namespace Questify.IntegrationTests;

[Collection("ActivityManagement")]
public sealed class ActivityManagementTests : IClassFixture<QuestifyApiFactory>, IAsyncLifetime
{
    private readonly QuestifyApiFactory _factory;

    public ActivityManagementTests(QuestifyApiFactory factory) => _factory = factory;

    [Fact]
    public async Task ListDetailAndArchiveActivity_StayOwnerScopedAndIdempotent()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var create = await client.PostAsJsonAsync("/api/v1/activities", CreateRequest("Gerenciar atividade"));
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var created = await create.Content.ReadFromJsonAsync<JsonDocument>();
        var id = created!.RootElement.GetProperty("id").GetGuid();

        var list = await client.GetFromJsonAsync<JsonDocument>("/api/v1/activities");
        Assert.Contains(list!.RootElement.EnumerateArray(), item => item.GetProperty("id").GetGuid() == id);

        var detail = await client.GetFromJsonAsync<JsonDocument>($"/api/v1/activities/{id}");
        Assert.Equal(id, detail!.RootElement.GetProperty("id").GetGuid());
        Assert.False(detail.RootElement.TryGetProperty("evaluation", out _));

        var archiveUri = new Uri($"/api/v1/activities/{id}/archive", UriKind.Relative);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync(archiveUri, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync(archiveUri, null)).StatusCode);
        var archived = await client.GetAsync(new Uri($"/api/v1/activities/{id}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, archived.StatusCode);
        Assert.Equal("Archived", (await archived.Content.ReadFromJsonAsync<JsonDocument>())!.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task UpdateWithNullRecurrence_ReturnsBadRequestInsteadOfServerError()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var create = await client.PostAsJsonAsync("/api/v1/activities", CreateRequest("Recorrência obrigatória"));
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var created = await create.Content.ReadFromJsonAsync<JsonDocument>();
        var id = created!.RootElement.GetProperty("id").GetGuid();

        var response = await client.PutAsJsonAsync($"/api/v1/activities/{id}", new
        {
            title = "Recorrência inválida",
            description = "Descrição",
            category = "Studies",
            weight = 3,
            difficulty = 3,
            estimatedDurationMinutes = 30,
            recurrence = (object?)null
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = await response.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.Equal("validation_error", problem!.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task UpdateOnlyRecurrence_RecalculatesXpAndPreservesEvaluationHistory()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var create = await client.PostAsJsonAsync("/api/v1/activities", CreateRequest("Recorrência"));
        using var created = await create.Content.ReadFromJsonAsync<JsonDocument>();
        var id = created!.RootElement.GetProperty("id").GetGuid();
        var originalXp = created.RootElement.GetProperty("xpReward").GetInt32();
        _factory.Evaluator.Reset();

        var update = await client.PutAsJsonAsync($"/api/v1/activities/{id}", new
        {
            title = "Recorrência",
            description = "Descrição",
            category = "Studies",
            weight = 3,
            difficulty = 3,
            estimatedDurationMinutes = 30,
            recurrence = new
            {
                type = "Daily",
                startDate = DateOnly.FromDateTime(_factory.Clock.GetUtcNow().UtcDateTime).AddDays(-10)
            }
        });

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        using var updated = await update.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.False(updated!.RootElement.TryGetProperty("evaluation", out _));
        Assert.NotEqual(originalXp, updated.RootElement.GetProperty("xpReward").GetInt32());
        Assert.Equal(0, _factory.Evaluator.CallCount);
        var startDate = DateOnly.Parse(
            updated.RootElement.GetProperty("recurrence").GetProperty("startDate").GetString()!,
            CultureInfo.InvariantCulture);
        Assert.True(startDate >= DateOnly.FromDateTime(_factory.Clock.GetUtcNow().UtcDateTime.AddHours(-3)).AddDays(1));

        var history = await client.GetFromJsonAsync<JsonDocument>($"/api/v1/activities/{id}/evaluations");
        Assert.Single(history!.RootElement.EnumerateArray());
    }

    [Fact]
    public async Task RelevantUpdate_CreatesNewestEvaluation_AndEvaluatorFailurePreservesState()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var create = await client.PostAsJsonAsync("/api/v1/activities", CreateRequest("Histórico"));
        using var created = await create.Content.ReadFromJsonAsync<JsonDocument>();
        var id = created!.RootElement.GetProperty("id").GetGuid();

        var update = await client.PutAsJsonAsync($"/api/v1/activities/{id}", new
        {
            title = "Histórico atualizado",
            description = "Descrição",
            category = "Work",
            weight = 4,
            difficulty = 2,
            estimatedDurationMinutes = 45,
            recurrence = new
            {
                type = "None",
                startDate = DateOnly.FromDateTime(_factory.Clock.GetUtcNow().UtcDateTime)
            }
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var history = await client.GetFromJsonAsync<JsonDocument>($"/api/v1/activities/{id}/evaluations");
        Assert.Equal(2, history!.RootElement.GetArrayLength());
        var newest = history.RootElement[0].GetProperty("inputHash").GetString();
        var oldest = history.RootElement[1].GetProperty("inputHash").GetString();
        Assert.NotEqual(newest, oldest);

        var failed = await client.PutAsJsonAsync($"/api/v1/activities/{id}", new
        {
            title = "[[falha]] não persistir",
            description = "Descrição",
            category = "Work",
            weight = 4,
            difficulty = 2,
            estimatedDurationMinutes = 45,
            recurrence = new
            {
                type = "None",
                startDate = DateOnly.FromDateTime(_factory.Clock.GetUtcNow().UtcDateTime)
            }
        });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);

        using var detail = await client.GetFromJsonAsync<JsonDocument>($"/api/v1/activities/{id}");
        Assert.Equal("Histórico atualizado", detail!.RootElement.GetProperty("title").GetString());
        var unchangedHistory = await client.GetFromJsonAsync<JsonDocument>($"/api/v1/activities/{id}/evaluations");
        Assert.Equal(2, unchangedHistory!.RootElement.GetArrayLength());
    }

    [Fact]
    public async Task UnchangedRelevantInputs_DoNotCreateAnotherEvaluation()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var request = CreateRequest("Sem mudança");
        var create = await client.PostAsJsonAsync("/api/v1/activities", request);
        using var created = await create.Content.ReadFromJsonAsync<JsonDocument>();
        var id = created!.RootElement.GetProperty("id").GetGuid();

        var update = await client.PutAsJsonAsync(new Uri($"/api/v1/activities/{id}", UriKind.Relative), request);

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var history = await client.GetFromJsonAsync<JsonDocument>($"/api/v1/activities/{id}/evaluations");
        Assert.Single(history!.RootElement.EnumerateArray());
    }

    [Fact]
    public async Task ListDefaultsToActiveAndSupportsStatusAndCategoryFilters()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var studies = await client.PostAsJsonAsync("/api/v1/activities", CreateRequest("Estudos"));
        using var studiesBody = await studies.Content.ReadFromJsonAsync<JsonDocument>();
        var studiesId = studiesBody!.RootElement.GetProperty("id").GetGuid();
        await client.PostAsJsonAsync("/api/v1/activities", new
        {
            title = "Saúde",
            description = "Descrição",
            category = "Health",
            weight = 3,
            difficulty = 3,
            estimatedDurationMinutes = 30,
            recurrence = new
            {
                type = "None",
                startDate = DateOnly.FromDateTime(_factory.Clock.GetUtcNow().UtcDateTime)
            }
        });
        await client.PostAsync(new Uri($"/api/v1/activities/{studiesId}/archive", UriKind.Relative), null);

        using var active = await client.GetAsync(new Uri("/api/v1/activities", UriKind.Relative));
        using var activeBody = await active.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.DoesNotContain(activeBody!.RootElement.EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == studiesId);

        using var archived = await client.GetAsync(new Uri(
            "/api/v1/activities?status=Archived&category=Studies",
            UriKind.Relative));
        using var archivedBody = await archived.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.Single(archivedBody!.RootElement.EnumerateArray());
        Assert.Equal(studiesId, archivedBody.RootElement[0].GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task ArchivedAndOtherOwnerUpdates_ReturnExpectedErrors()
    {
        using var owner = await CreateAuthenticatedClientAsync();
        var create = await owner.PostAsJsonAsync("/api/v1/activities", CreateRequest("Protegida"));
        using var created = await create.Content.ReadFromJsonAsync<JsonDocument>();
        var id = created!.RootElement.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent,
            (await owner.PostAsync(new Uri($"/api/v1/activities/{id}/archive", UriKind.Relative), null)).StatusCode);

        var archivedUpdate = await owner.PutAsJsonAsync(new Uri($"/api/v1/activities/{id}", UriKind.Relative), CreateRequest("Alterar"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, archivedUpdate.StatusCode);

    }

    [Fact]
    public async Task ListAndHistory_AreIsolatedFromOtherOwners()
    {
        using var owner = await CreateAuthenticatedClientAsync();
        var create = await owner.PostAsJsonAsync("/api/v1/activities", CreateRequest("Isolada"));
        using var created = await create.Content.ReadFromJsonAsync<JsonDocument>();
        var id = created!.RootElement.GetProperty("id").GetGuid();

        using var otherOwner = await CreateAuthenticatedClientAsync();
        using var list = await otherOwner.GetAsync(new Uri("/api/v1/activities", UriKind.Relative));
        using var listBody = await list.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.DoesNotContain(listBody!.RootElement.EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == id);

        var history = await otherOwner.GetAsync(
            new Uri($"/api/v1/activities/{id}/evaluations", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, history.StatusCode);
    }

    [Fact]
    public async Task OptimisticConcurrency_IsTranslatedToConflict()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var create = await client.PostAsJsonAsync("/api/v1/activities", CreateRequest("Concorrência"));
        using var created = await create.Content.ReadFromJsonAsync<JsonDocument>();
        var id = created!.RootElement.GetProperty("id").GetGuid();

        using var staleScope = _factory.Services.CreateScope();
        var staleDb = staleScope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        var staleActivity = await staleDb.Activities.SingleAsync(activity => activity.Id == id);
        staleDb.Entry(staleActivity).Property(nameof(staleActivity.Title)).CurrentValue = "Atualização obsoleta";

        using (var currentScope = _factory.Services.CreateScope())
        {
            var currentDb = currentScope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
            await currentDb.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE activities SET title = {"Atualização atual"} WHERE id = {id}");
        }

        var unitOfWork = staleScope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            unitOfWork.ExecuteInTransactionAsync(_ => Task.CompletedTask));

        Assert.Equal("concurrency_conflict", exception.Code);
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync()
    {
        var client = _factory.CreateClient();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var registration = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = $"management.{suffix}@example.com",
            username = $"management_{suffix}",
            displayName = "Gerenciamento",
            password = "Senha-forte-123!",
            timeZoneId = "America/Sao_Paulo"
        });
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        using var payload = await registration.Content.ReadFromJsonAsync<JsonDocument>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            payload!.RootElement.GetProperty("accessToken").GetString());
        return client;
    }

    private object CreateRequest(string title) => new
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
            startDate = DateOnly.FromDateTime(_factory.Clock.GetUtcNow().UtcDateTime)
        }
    };

    public Task InitializeAsync() => _factory.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;
}

[CollectionDefinition("ActivityManagement", DisableParallelization = true)]
[SuppressMessage("Performance", "CA1812", Justification = "xUnit instantiates collection definitions.")]
internal sealed class ActivityManagementTestCollection
{
}
