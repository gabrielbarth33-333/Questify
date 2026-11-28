using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Questify.API.Extensions;
using Questify.API;
using Questify.API.Middleware;
using Questify.Domain.Exceptions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Questify.IntegrationTests;

public sealed class HealthTests : IClassFixture<QuestifyApiFactory>
{
    private readonly QuestifyApiFactory _factory;

    public HealthTests(QuestifyApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task GetHealth_ReturnsOk()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync(new Uri("/health", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task DomainException_MapsTo422_WithCodeAndTraceId()
    {
        var middleware = new ExceptionHandlingMiddleware(
            static _ => throw new DomainException("domain_rule_broken", "Domain rule was violated."));
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        context.TraceIdentifier = "trace-test-001";

        await middleware.InvokeAsync(context, NullLogger<ExceptionHandlingMiddleware>.Instance);

        Assert.Equal(StatusCodes.Status422UnprocessableEntity, context.Response.StatusCode);
        Assert.Equal("application/problem+json", context.Response.ContentType);

        context.Response.Body.Position = 0;
        var payload = await JsonDocument.ParseAsync(context.Response.Body);

        Assert.Equal("domain_rule_broken", payload.RootElement.GetProperty("code").GetString());
        Assert.Equal("trace-test-001", payload.RootElement.GetProperty("traceId").GetString());
    }

    [Theory]
    [InlineData("appsettings.json")]
    [InlineData("appsettings.Development.json")]
    public void AppsettingsFiles_DoNotCommitJwtSecret(string appsettingsFileName)
    {
        var repositoryRoot = GetRepositoryRoot();
        var configuration = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(repositoryRoot, appsettingsFileName), optional: false)
            .Build();

        Assert.True(string.IsNullOrWhiteSpace(configuration["Jwt:Secret"]));
    }

    [Fact]
    public async Task InvokeAsync_WhenResponseHasStarted_RethrowsOriginalException()
    {
        var expectedException = new InvalidOperationException("original exception");
        var middleware = new ExceptionHandlingMiddleware(async context =>
        {
            throw expectedException;
        });
        var context = new DefaultHttpContext();
        context.Features.Set<IHttpResponseFeature>(new StartedResponseFeature());

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            middleware.InvokeAsync(context, NullLogger<ExceptionHandlingMiddleware>.Instance));

        Assert.Same(expectedException, thrown);
    }

    [Fact]
    public void AddQuestifyApiServices_Throws_WhenJwtSecretMissing()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = "Host=localhost;Port=5432;Database=questify_test;Username=questify;Password=questify",
                ["Jwt:Issuer"] = "Questify.Test",
                ["Jwt:Audience"] = "Questify.Test.Client",
                ["Auth:AccessTokenMinutes"] = "60",
                ["Cors:AllowedOrigins:0"] = "http://localhost:3000"
            })
            .Build();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddQuestifyApiServices(configuration, new TestHostEnvironment()));

        Assert.Contains("Jwt:Secret", exception.Message, StringComparison.Ordinal);
    }

    private static string GetRepositoryRoot()
    {
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
    }
}

public sealed class QuestifyApiFactory : WebApplicationFactory<Program>
{
    public QuestifyApiFactory()
    {
        Environment.SetEnvironmentVariable("Jwt__Secret", "questify-test-only-jwt-secret-value-123456");
        Environment.SetEnvironmentVariable("Jwt__Issuer", "Questify.Test");
        Environment.SetEnvironmentVariable("Jwt__Audience", "Questify.Client");
        Environment.SetEnvironmentVariable("Auth__AccessTokenMinutes", "60");
        Environment.SetEnvironmentVariable("Cors__AllowedOrigins__0", "http://localhost:3000");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment("Test");
    }

    protected override void Dispose(bool disposing)
    {
        Environment.SetEnvironmentVariable("Jwt__Secret", null);
        Environment.SetEnvironmentVariable("Jwt__Issuer", null);
        Environment.SetEnvironmentVariable("Jwt__Audience", null);
        Environment.SetEnvironmentVariable("Auth__AccessTokenMinutes", null);
        Environment.SetEnvironmentVariable("Cors__AllowedOrigins__0", null);
        base.Dispose(disposing);
    }
}

public sealed class TestHostEnvironment : IHostEnvironment
{
    public string EnvironmentName { get; set; } = "Test";
    public string ApplicationName { get; set; } = "Questify.API.Tests";
    public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}

internal sealed class StartedResponseFeature : IHttpResponseFeature
{
    public int StatusCode { get; set; } = StatusCodes.Status200OK;
    public string? ReasonPhrase { get; set; }
    public IHeaderDictionary Headers { get; set; } = new HeaderDictionary();
    public Stream Body { get; set; } = Stream.Null;
    public bool HasStarted => true;
    public void OnCompleted(Func<object, Task> callback, object state) { }
    public void OnStarting(Func<object, Task> callback, object state) { }
}
