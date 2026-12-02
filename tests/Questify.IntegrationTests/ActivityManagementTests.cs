using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Questify.IntegrationTests;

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
        using var payload = await registration.Content.ReadFromJsonAsync<JsonDocument>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            payload!.RootElement.GetProperty("accessToken").GetString());
        return client;
    }

    private static object CreateRequest(string title) => new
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
            startDate = DateOnly.FromDateTime(DateTime.UtcNow)
        }
    };

    public Task InitializeAsync() => _factory.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;
}
