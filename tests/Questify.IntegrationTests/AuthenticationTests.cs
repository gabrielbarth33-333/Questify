using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Questify.Infrastructure.Data;
using Xunit;

namespace Questify.IntegrationTests;

public sealed class AuthenticationTests : IClassFixture<QuestifyApiFactory>
{
    private readonly QuestifyApiFactory _factory;

    public AuthenticationTests(QuestifyApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Register_CreatesUserProgressAndReturnsToken()
    {
        using var client = _factory.CreateClient();
        var request = ValidRegisterRequest() with
        {
            Email = "MiXeD.Email@example.com",
            Username = "MiXeD_User"
        };

        var response = await client.PostAsJsonAsync("/api/v1/auth/register", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var payload = await ReadJsonAsync(response);
        var userElement = payload.RootElement.GetProperty("user");
        var userId = userElement.GetProperty("id").GetGuid();
        var normalizedEmail = userElement.GetProperty("email").GetString();
        var normalizedUsername = userElement.GetProperty("username").GetString();
        var accessToken = payload.RootElement.GetProperty("token").GetProperty("accessToken").GetString();

        Assert.NotEqual(Guid.Empty, userId);
        Assert.False(string.IsNullOrWhiteSpace(accessToken));
        Assert.Equal("mixed.email@example.com", normalizedEmail);
        Assert.Equal("mixed_user", normalizedUsername);

        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        var user = await dbContext.Users.SingleAsync(entry => entry.Email == "mixed.email@example.com");
        var progress = await dbContext.UserProgresses.SingleOrDefaultAsync(entry => entry.UserId == user.Id);

        Assert.NotNull(progress);
    }

    [Fact]
    public async Task RegisterDuplicateEmail_ReturnsConflictCode()
    {
        using var client = _factory.CreateClient();
        var request = ValidRegisterRequest();
        var duplicateByCase = request with { Email = request.Email.ToUpperInvariant() };

        await client.PostAsJsonAsync("/api/v1/auth/register", request);
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", duplicateByCase);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("email_already_registered", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task RegisterDuplicateUsername_ReturnsConflictCode()
    {
        using var client = _factory.CreateClient();
        var request = ValidRegisterRequest();
        var duplicateByCase = request with
        {
            Email = $"new-{Guid.NewGuid():N}@example.com",
            Username = request.Username.ToUpperInvariant()
        };

        await client.PostAsJsonAsync("/api/v1/auth/register", request);
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", duplicateByCase);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("username_already_taken", await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task RegisterInvalidTimeZone_ReturnsValidationError()
    {
        using var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            ValidRegisterRequest() with { TimeZoneId = "Invalid/TimeZone" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_error", await ReadProblemCodeAsync(response));
    }

    private static RegisterRequestContract ValidRegisterRequest()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        return new RegisterRequestContract(
            $"user.{suffix}@example.com",
            $"user_{suffix}",
            "Usuário de Teste",
            "Senha-forte-123!",
            "America/Sao_Paulo");
    }

    private static async Task<string?> ReadProblemCodeAsync(HttpResponseMessage response)
    {
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var json = await JsonDocument.ParseAsync(stream);
        return json.RootElement.GetProperty("code").GetString();
    }

    private static Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response)
    {
        return response.Content.ReadFromJsonAsync<JsonDocument>()!;
    }

    private sealed record RegisterRequestContract(
        string Email,
        string Username,
        string DisplayName,
        string Password,
        string TimeZoneId);
}
