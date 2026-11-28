using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Questify.Application.DTOs;
using Xunit;

namespace Questify.IntegrationTests;

public sealed class LoginTests : IClassFixture<QuestifyApiFactory>, IAsyncLifetime
{
    private readonly QuestifyApiFactory _factory;

    public LoginTests(QuestifyApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task LoginWithRegisteredCredentials_ReturnsJwtWithUserClaims()
    {
        using var client = _factory.CreateClient();
        var registered = await RegisterAsync(client);

        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            emailOrUsername = "ana.silva",
            password = "Senha-forte-123!"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(payload);

        var principal = ValidateJwt(payload!.AccessToken);
        Assert.Equal(registered.User.Id.ToString(), principal.FindFirstValue(ClaimTypes.NameIdentifier));

        var token = new JwtSecurityTokenHandler().ReadJwtToken(payload.AccessToken);
        Assert.Equal(registered.User.Id.ToString(), token.Subject);
        Assert.Contains(token.Claims, claim => claim.Type == "email");
    }

    [Fact]
    public async Task LoginWithWrongPassword_ReturnsGenericUnauthorized()
    {
        using var client = _factory.CreateClient();
        await RegisterAsync(client);

        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            emailOrUsername = "ana.silva",
            password = "senha-incorreta"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Credenciais inválidas.", await ReadProblemDetailAsync(response));
    }

    [Fact]
    public async Task LoginWithMissingUser_ReturnsSameUnauthorizedPayloadAsWrongPassword()
    {
        using var client = _factory.CreateClient();
        await RegisterAsync(client);

        var wrongPasswordResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            emailOrUsername = "ana.silva",
            password = "senha-incorreta"
        });
        var missingUserResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            emailOrUsername = "nao.existe",
            password = "Senha-forte-123!"
        });

        var wrongPasswordProblem = await ReadProblemAsync(wrongPasswordResponse);
        var missingUserProblem = await ReadProblemAsync(missingUserResponse);

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPasswordResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, missingUserResponse.StatusCode);
        Assert.Equal(wrongPasswordProblem.Code, missingUserProblem.Code);
        Assert.Equal(wrongPasswordProblem.Title, missingUserProblem.Title);
        Assert.Equal(wrongPasswordProblem.Detail, missingUserProblem.Detail);
        Assert.Equal(wrongPasswordProblem.Type, missingUserProblem.Type);
    }

    [Fact]
    public async Task Login_WhenRateLimitExceeded_ReturnsTooManyRequestsWithRetryAfter()
    {
        using var client = _factory.CreateClient();

        HttpResponseMessage? throttled = null;
        for (var attempt = 0; attempt < 15; attempt++)
        {
            var response = await client.PostAsJsonAsync("/api/v1/auth/login", new
            {
                emailOrUsername = "nao.existe",
                password = "senha-incorreta"
            });

            if (response.StatusCode == (HttpStatusCode)429)
            {
                throttled = response;
                break;
            }

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        Assert.NotNull(throttled);
        Assert.True(throttled!.Headers.RetryAfter is not null);
        Assert.StartsWith("application/problem+json", throttled.Content.Headers.ContentType?.ToString(), StringComparison.OrdinalIgnoreCase);

        var problem = await ReadProblemAsync(throttled);
        Assert.Equal("https://questify.local/errors/rate_limit_exceeded", problem.Type);
        Assert.Equal("Limite de requisições excedido", problem.Title);
        Assert.Equal(429, problem.Status);
        Assert.Equal("Muitas tentativas de autenticação. Tente novamente em instantes.", problem.Detail);
        Assert.Equal("rate_limit_exceeded", problem.Code);
        Assert.False(string.IsNullOrWhiteSpace(problem.TraceId));
        Assert.Equal(throttled.Headers.GetValues("traceId").Single(), problem.TraceId);
    }

    private ClaimsPrincipal ValidateJwt(string accessToken)
    {
        using var scope = _factory.Services.CreateScope();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var validationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ValidIssuer = configuration["Jwt:Issuer"],
            ValidAudience = configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["Jwt:Secret"]!)),
            ClockSkew = TimeSpan.FromMinutes(1)
        };

        var handler = new JwtSecurityTokenHandler();
        return handler.ValidateToken(accessToken, validationParameters, out _);
    }

    private static async Task<AuthResponse> RegisterAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = "ana.silva@example.com",
            username = "ana.silva",
            displayName = "Ana Silva",
            password = "Senha-forte-123!",
            timeZoneId = "America/Sao_Paulo"
        });

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(payload);
        return payload!;
    }

    private static async Task<string?> ReadProblemDetailAsync(HttpResponseMessage response)
    {
        var problem = await ReadProblemAsync(response);
        return problem.Detail;
    }

    private static async Task<ProblemPayload> ReadProblemAsync(HttpResponseMessage response)
    {
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var document = await JsonDocument.ParseAsync(stream);
        return new ProblemPayload(
            document.RootElement.GetProperty("type").GetString(),
            document.RootElement.GetProperty("title").GetString(),
            document.RootElement.GetProperty("detail").GetString(),
            document.RootElement.GetProperty("code").GetString(),
            document.RootElement.GetProperty("status").GetInt32(),
            document.RootElement.GetProperty("traceId").GetString());
    }

    public Task InitializeAsync()
    {
        return _factory.ResetDatabaseAsync();
    }

    public Task DisposeAsync()
    {
        return Task.CompletedTask;
    }

    private sealed record ProblemPayload(
        string? Type,
        string? Title,
        string? Detail,
        string? Code,
        int? Status,
        string? TraceId);
}
