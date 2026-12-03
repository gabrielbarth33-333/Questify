using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.RateLimiting;
using System.Collections;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Logging.Abstractions;
using Questify.API.Extensions;
using Questify.API;
using Questify.API.Middleware;
using Questify.Domain.Exceptions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Infrastructure.AI;
using Questify.Infrastructure.Authentication;
using Questify.Infrastructure.Data;
using Questify.Infrastructure.Repositories;
using Testcontainers.PostgreSql;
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

        Assert.Equal("Regra de domínio violada", payload.RootElement.GetProperty("title").GetString());
        Assert.Equal("Domain rule was violated.", payload.RootElement.GetProperty("detail").GetString());
        Assert.Equal("https://questify.local/errors/domain_rule_broken", payload.RootElement.GetProperty("type").GetString());
        Assert.Equal("domain_rule_broken", payload.RootElement.GetProperty("code").GetString());
        Assert.Equal("trace-test-001", payload.RootElement.GetProperty("traceId").GetString());
    }

    [Fact]
    public async Task ValidationException_MapsTo400_WithPortugueseProblemDetails()
    {
        var middleware = new ExceptionHandlingMiddleware(
            static _ => throw new ValidationException("validation_error", "Dados de entrada inválidos."));
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context, NullLogger<ExceptionHandlingMiddleware>.Instance);

        context.Response.Body.Position = 0;
        var payload = await JsonDocument.ParseAsync(context.Response.Body);

        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
        Assert.Equal("Requisição inválida", payload.RootElement.GetProperty("title").GetString());
        Assert.Equal("Dados de entrada inválidos.", payload.RootElement.GetProperty("detail").GetString());
        Assert.Equal("https://questify.local/errors/validation_error", payload.RootElement.GetProperty("type").GetString());
        Assert.Equal("validation_error", payload.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task AiEvaluationUnavailable_MapsToGenericPortugueseDetailWithoutProviderMessage()
    {
        const string providerMessage = "Anthropic API key sk-secret-provider-detail was rejected.";
        var middleware = new ExceptionHandlingMiddleware(
            _ => throw new ExternalServiceUnavailableException(
                "ai_evaluation_unavailable",
                providerMessage));
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context, NullLogger<ExceptionHandlingMiddleware>.Instance);

        context.Response.Body.Position = 0;
        var payload = await JsonDocument.ParseAsync(context.Response.Body);

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
        Assert.Equal("Serviço indisponível", payload.RootElement.GetProperty("title").GetString());
        Assert.Equal(
            "O avaliador de atividades está indisponível.",
            payload.RootElement.GetProperty("detail").GetString());
        Assert.Equal("ai_evaluation_unavailable", payload.RootElement.GetProperty("code").GetString());
        Assert.Equal("30", context.Response.Headers["Retry-After"].ToString());
        Assert.DoesNotContain(providerMessage, payload.RootElement.GetProperty("detail").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnexpectedException_MapsTo500_WithoutLeakingOriginalMessage()
    {
        const string leakedMessage = "sql-password-exposed";
        var middleware = new ExceptionHandlingMiddleware(
            static _ => throw new InvalidOperationException(leakedMessage));
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context, NullLogger<ExceptionHandlingMiddleware>.Instance);

        context.Response.Body.Position = 0;
        var payload = await JsonDocument.ParseAsync(context.Response.Body);
        var detail = payload.RootElement.GetProperty("detail").GetString();
        Assert.NotNull(detail);

        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        Assert.Equal("Erro interno do servidor", payload.RootElement.GetProperty("title").GetString());
        Assert.Equal("https://questify.local/errors/internal_error", payload.RootElement.GetProperty("type").GetString());
        Assert.Equal("internal_error", payload.RootElement.GetProperty("code").GetString());
        Assert.Equal("Ocorreu um erro interno inesperado. Tente novamente mais tarde.", detail);
        Assert.DoesNotContain(leakedMessage, detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnexpectedException_DoesNotLogOriginalException()
    {
        const string leakedMessage = "sql-password-exposed";
        var logger = new CapturingLogger();
        var middleware = new ExceptionHandlingMiddleware(
            static _ => throw new InvalidOperationException(leakedMessage));
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context, logger);

        Assert.Single(logger.Exceptions);
        Assert.Null(logger.Exceptions[0]);
        Assert.DoesNotContain(
            leakedMessage,
            string.Join(Environment.NewLine, logger.Messages),
            StringComparison.Ordinal);
    }

    [Fact]
    public void AiEvaluationPartition_UsesAuthenticatedUserId()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.5");
        context.User = new ClaimsPrincipal(new ClaimsIdentity(
            new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "user-42")
            },
            authenticationType: "TestAuth"));

        var partitionKey = InvokeAiEvaluationPartitionResolver(context);

        Assert.Equal("user:user-42", partitionKey);
    }

    [Fact]
    public void AiEvaluationPartition_UsesIpFallback_ForUnauthenticatedRequest()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.6");
        context.User = new ClaimsPrincipal(new ClaimsIdentity());

        var partitionKey = InvokeAiEvaluationPartitionResolver(context);

        Assert.Equal("ip:203.0.113.6", partitionKey);
    }

    [Fact]
    public void AiEvaluationPartition_UsesIpFallback_WhenAuthenticatedUserIdMissing()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.7");
        context.User = new ClaimsPrincipal(new ClaimsIdentity(authenticationType: "TestAuth"));

        var partitionKey = InvokeAiEvaluationPartitionResolver(context);

        Assert.Equal("ip:203.0.113.7", partitionKey);
    }

    [Fact]
    public void AiEvaluationRateLimitPolicy_AllowsTwentyRequestsPerHourPerUserPartition()
    {
        var services = new ServiceCollection();
        services.AddQuestifyApiServices(CreateValidConfiguration(), new TestHostEnvironment());
        using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<RateLimiterOptions>>().Value;
        var context = new DefaultHttpContext();
        context.User = new ClaimsPrincipal(new ClaimsIdentity(
            new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "user-rate")
            },
            authenticationType: "TestAuth"));

        var partition = InvokeRateLimitPolicy(options, ServiceCollectionExtensions.AiEvaluationRateLimitPolicy, context);
        Assert.Equal("user:user-rate", InvokeAiEvaluationPartitionResolver(context));

        var policyPartitionKey = GetMemberValue(partition, "PartitionKey");
        Assert.NotNull(policyPartitionKey);

        var factory = GetMemberValue(partition, "Factory");
        Assert.NotNull(factory);

        var limiter = factory!.GetType().GetMethod("Invoke")!.Invoke(factory, new[] { policyPartitionKey }) as RateLimiter;
        Assert.NotNull(limiter);

        using var disposableLimiter = limiter!;
        for (var attempt = 0; attempt < 20; attempt++)
        {
            Assert.True(disposableLimiter.AttemptAcquire(1).IsAcquired);
        }

        Assert.False(disposableLimiter.AttemptAcquire(1).IsAcquired);
    }

    [Fact]
    public void AuthRateLimitPolicy_UsesTestPartitionHeaderInIntegrationEnvironment()
    {
        var services = new ServiceCollection();
        var environment = new TestHostEnvironment { EnvironmentName = "IntegrationTests" };
        services.AddQuestifyApiServices(CreateValidConfiguration(), environment);
        using var provider = services.BuildServiceProvider();

        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("127.0.0.1");
        context.Request.Headers["X-Test-RateLimit-Partition"] = "client-a";

        Assert.Equal("test:client-a", InvokeAuthPartitionResolver(context, environment));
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

    [Theory]
    [InlineData("appsettings.json")]
    [InlineData("appsettings.Development.json")]
    public void AppsettingsFiles_DoNotCommitDefaultDatabasePassword(string appsettingsFileName)
    {
        var repositoryRoot = GetRepositoryRoot();
        var filePath = Path.Combine(repositoryRoot, appsettingsFileName);
        var appsettingsRaw = File.ReadAllText(filePath);

        Assert.DoesNotContain("Password=questify", appsettingsRaw, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task InvokeAsync_WhenResponseHasStarted_RethrowsOriginalException()
    {
        var expectedException = new InvalidOperationException("original exception");
        var middleware = new ExceptionHandlingMiddleware(_ => Task.FromException(expectedException));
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
                ["Limits:MaxGroupsPerUser"] = "10",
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

    private static IConfiguration CreateValidConfiguration()
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = "Host=localhost;Port=5432;Database=questify_test;Username=questify;Password=questify",
                ["Jwt:Secret"] = "questify-test-only-jwt-secret-value-123456",
                ["Jwt:Issuer"] = "Questify.Test",
                ["Jwt:Audience"] = "Questify.Test.Client",
                ["Auth:AccessTokenMinutes"] = "60",
                ["Limits:MaxGroupsPerUser"] = "10",
                ["Cors:AllowedOrigins:0"] = "http://localhost:3000"
            })
            .Build();
    }

    private static string? InvokeAiEvaluationPartitionResolver(HttpContext context)
    {
        var resolver = typeof(ServiceCollectionExtensions).GetMethod(
            "ResolveAiEvaluationPartitionKey",
            BindingFlags.Static | BindingFlags.NonPublic);

        Assert.NotNull(resolver);
        return resolver!.Invoke(null, new object[] { context }) as string;
    }

    private static string? InvokeAuthPartitionResolver(HttpContext context, IHostEnvironment environment)
    {
        var resolver = typeof(ServiceCollectionExtensions).GetMethod(
            "ResolveAuthPartitionKey",
            BindingFlags.Static | BindingFlags.NonPublic);

        Assert.NotNull(resolver);
        return resolver!.Invoke(null, new object[] { context, environment }) as string;
    }

    private static object InvokeRateLimitPolicy(RateLimiterOptions options, string policyName, HttpContext context)
    {
        var policy = ResolveRateLimitPolicy(options, policyName);
        var getPartition = policy.GetType().GetMethod("GetPartition", BindingFlags.Public | BindingFlags.Instance);
        Assert.NotNull(getPartition);

        var partition = getPartition!.Invoke(policy, new object[] { context });
        Assert.NotNull(partition);
        return partition!;
    }

    private static object ResolveRateLimitPolicy(RateLimiterOptions options, string policyName)
    {
        var map = typeof(RateLimiterOptions).GetField("_policyMap", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(options)
            ?? typeof(RateLimiterOptions).GetProperty("PolicyMap", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(options);
        Assert.NotNull(map);

        if (map is IDictionary dictionary)
        {
            var dictionaryPolicy = dictionary[policyName];
            Assert.NotNull(dictionaryPolicy);
            return dictionaryPolicy!;
        }

        var tryGetValue = map!.GetType().GetMethod("TryGetValue");
        Assert.NotNull(tryGetValue);

        var arguments = new object?[] { policyName, null };
        var found = (bool)(tryGetValue!.Invoke(map, arguments) ?? false);
        Assert.True(found);
        Assert.NotNull(arguments[1]);
        return arguments[1]!;
    }

    private static object? GetMemberValue(object instance, string memberName)
    {
        var bindingFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var property = instance.GetType().GetProperty(memberName, bindingFlags);
        if (property is not null)
        {
            return property.GetValue(instance);
        }

        var field = instance.GetType().GetField(memberName, bindingFlags);
        return field?.GetValue(instance);
    }

    private sealed class CapturingLogger : ILogger<ExceptionHandlingMiddleware>
    {
        public List<Exception?> Exceptions { get; } = [];

        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            return NullScope.Instance;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Exceptions.Add(exception);
            Messages.Add(formatter(state, exception));
        }

        private sealed class NullScope : IDisposable
        {
            public static NullScope Instance { get; } = new();

            public void Dispose()
            {
            }
        }
    }
}

public sealed class QuestifyApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public string DatabaseConnectionString => _postgresContainer.GetConnectionString();

    public static readonly DateTimeOffset DefaultUtcNow =
        new(2030, 12, 1, 22, 30, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _postgresContainer = new PostgreSqlBuilder()
        .WithImage("postgres:16")
        .WithDatabase($"questify_tests_{Guid.NewGuid():N}")
        .WithUsername("questify")
        .WithPassword("questify")
        .Build();
    public CountingActivityEvaluator Evaluator { get; } = new();
    internal FakeTimeProvider Clock { get; } = new(DefaultUtcNow);
    internal CancellationProbeState CancellationProbe { get; } = new();
    private bool _containerDisposed;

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

        builder.ConfigureAppConfiguration((_, configurationBuilder) =>
        {
            configurationBuilder.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = _postgresContainer.GetConnectionString(),
                ["Jwt:Secret"] = "questify-test-only-jwt-secret-value-123456",
                ["Jwt:Issuer"] = "Questify.Test",
                ["Jwt:Audience"] = "Questify.Client",
                ["Auth:AccessTokenMinutes"] = "60",
                ["Limits:MaxGroupsPerUser"] = "10",
                ["Cors:AllowedOrigins:0"] = "http://localhost:3000"
            });
        });
        builder.UseEnvironment("IntegrationTests");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IActivityEvaluator>();
            services.AddSingleton<IActivityEvaluator>(Evaluator);
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.RemoveAll<ITokenService>();
            services.AddScoped<ITokenService>(serviceProvider =>
                new JwtTokenService(
                    serviceProvider.GetRequiredService<JwtTokenConfiguration>(),
                    TimeProvider.System));
            services.RemoveAll<ICompletionRepository>();
            services.AddScoped<CompletionRepository>();
            services.AddScoped<ICompletionRepository>(serviceProvider =>
                new CancellationObservingCompletionRepository(
                    serviceProvider.GetRequiredService<CompletionRepository>(),
                    CancellationProbe));
        });
    }

    protected override void ConfigureClient(HttpClient client)
    {
        ArgumentNullException.ThrowIfNull(client);
        base.ConfigureClient(client);
        client.DefaultRequestHeaders.Add(
            ServiceCollectionExtensions.TestRateLimitPartitionHeader,
            Guid.NewGuid().ToString("N"));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            DisposeContainerSync();
        }

        Environment.SetEnvironmentVariable("Jwt__Secret", null);
        Environment.SetEnvironmentVariable("Jwt__Issuer", null);
        Environment.SetEnvironmentVariable("Jwt__Audience", null);
        Environment.SetEnvironmentVariable("Auth__AccessTokenMinutes", null);
        Environment.SetEnvironmentVariable("Cors__AllowedOrigins__0", null);
        base.Dispose(disposing);
    }

    Task IAsyncLifetime.InitializeAsync()
    {
        return InitializeContainerAsync();
    }

    Task IAsyncLifetime.DisposeAsync()
    {
        return DisposeContainerAsync();
    }

    private async Task InitializeContainerAsync()
    {
        await _postgresContainer.StartAsync();
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", _postgresContainer.GetConnectionString());
    }

    private async Task DisposeContainerAsync()
    {
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", null);
        if (_containerDisposed)
        {
            return;
        }

        await _postgresContainer.DisposeAsync().AsTask();
        _containerDisposed = true;
    }

    public async Task ResetDatabaseAsync()
    {
        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        await dbContext.Database.ExecuteSqlRawAsync("TRUNCATE TABLE \"user_progress\", \"users\" RESTART IDENTITY CASCADE;");
    }

    internal sealed class FakeTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = utcNow;

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void SetUtcNow(DateTimeOffset utcNow) => _utcNow = utcNow;
    }

    internal sealed class CancellationProbeState
    {
        private TaskCompletionSource<object?> _observed =
            CreateCompletionSource();

        public bool BlockUntilCancellation { get; set; }

        public bool CancellationWasObserved { get; private set; }

        public Task WaitUntilObservedAsync() => _observed.Task;

        public void Observe(CancellationToken cancellationToken)
        {
            _observed.TrySetResult(null);
            if (cancellationToken.IsCancellationRequested)
            {
                CancellationWasObserved = true;
            }
        }

        public void MarkCancellationObserved() => CancellationWasObserved = true;

        public void Reset()
        {
            BlockUntilCancellation = false;
            CancellationWasObserved = false;
            _observed = CreateCompletionSource();
        }

        private static TaskCompletionSource<object?> CreateCompletionSource() =>
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private void DisposeContainerSync()
    {
        if (_containerDisposed)
        {
            return;
        }

        Environment.SetEnvironmentVariable("ConnectionStrings__Default", null);
        _postgresContainer.DisposeAsync().AsTask().GetAwaiter().GetResult();
        _containerDisposed = true;
    }
}

public sealed class CountingActivityEvaluator : IActivityEvaluator
{
    private readonly FakeActivityEvaluator inner = new();

    public int CallCount { get; private set; }

    public void Reset() => CallCount = 0;

    public Task<ActivityEvaluationResult> EvaluateAsync(
        ActivityEvaluationRequest request,
        CancellationToken cancellationToken)
    {
        CallCount++;
        return inner.EvaluateAsync(request, cancellationToken);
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
