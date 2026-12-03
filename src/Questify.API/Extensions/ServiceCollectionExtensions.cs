using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using System.Security.Claims;
using System.Globalization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Questify.API.Security;
using Questify.Application;
using Questify.Application.Abstractions;
using Questify.Infrastructure;
using Questify.Infrastructure.Authentication;

namespace Questify.API.Extensions;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Maintainability",
    "CA1506:Avoid excessive class coupling",
    Justification = "This composition root intentionally configures the API framework and infrastructure boundaries.")]
public static class ServiceCollectionExtensions
{
    public const string CorsPolicyName = "questify-default";
    public const string AuthRateLimitPolicy = "auth";
    public const string AiEvaluationRateLimitPolicy = "ai-evaluation";
    public const string TestRateLimitPartitionHeader = "X-Test-RateLimit-Partition";
    private const string ProblemJsonContentType = "application/problem+json";
    private const string TraceIdItemKey = "traceId";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static IServiceCollection AddQuestifyApiServices(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        services
            .AddControllers(options => options.Filters.Add(new ProducesAttribute("application/json")))
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
            })
            .Services
            .AddApplication()
            .AddInfrastructure(configuration)
            .AddHttpContextAccessor()
            .AddScoped<ICurrentUser, CurrentUser>()
            .AddSingleton(TimeProvider.System);

        ConfigureAuthentication(services, configuration);
        ConfigureApiBehavior(services);
        ConfigureAuthorization(services);
        ConfigureCors(services, configuration);
        ConfigureRateLimiting(services, environment);
        ConfigureSwagger(services, environment);

        return services;
    }

    private static void ConfigureApiBehavior(IServiceCollection services)
    {
        services.Configure<ApiBehaviorOptions>(options =>
        {
            options.InvalidModelStateResponseFactory = context =>
            {
                var traceId = ResolveTraceId(context.HttpContext);
                var payload = new
                {
                    type = "https://questify.local/errors/validation_error",
                    title = "Requisição inválida",
                    status = StatusCodes.Status400BadRequest,
                    detail = "A requisição contém dados inválidos.",
                    code = "validation_error",
                    traceId
                };
                return new BadRequestObjectResult(payload)
                {
                    ContentTypes = { ProblemJsonContentType }
                };
            };
        });
    }

    private static void ConfigureAuthentication(IServiceCollection services, IConfiguration configuration)
    {
        var jwtSettings = JwtTokenConfiguration.FromConfiguration(configuration);

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateIssuerSigningKey = true,
                    ValidateLifetime = true,
                    ValidIssuer = jwtSettings.Issuer,
                    ValidAudience = jwtSettings.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Secret)),
                    ClockSkew = TimeSpan.FromMinutes(1)
                };
            });
    }

    private static void ConfigureAuthorization(IServiceCollection services)
    {
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build());
    }

    private static void ConfigureCors(IServiceCollection services, IConfiguration configuration)
    {
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
        if (origins is null || origins.Length == 0)
        {
            throw new InvalidOperationException("Cors:AllowedOrigins must contain at least one origin.");
        }

        services.AddCors(options =>
        {
            options.AddPolicy(CorsPolicyName, policy =>
            {
                policy
                    .WithOrigins(origins)
                    .AllowAnyHeader()
                    .AllowAnyMethod();
            });
        });
    }

    private static void ConfigureRateLimiting(IServiceCollection services, IHostEnvironment environment)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = OnRateLimitRejected;

            options.AddPolicy(AuthRateLimitPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: ResolveAuthPartitionKey(context, environment),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 10,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        AutoReplenishment = true
                    }));

            options.AddPolicy(AiEvaluationRateLimitPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: ResolveAiEvaluationPartitionKey(context),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 20,
                        Window = TimeSpan.FromHours(1),
                        QueueLimit = 0,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        AutoReplenishment = true
                    }));
        });
    }

    private static string ResolveAuthPartitionKey(HttpContext context, IHostEnvironment environment)
    {
        if (environment.IsEnvironment("IntegrationTests")
            && context.Request.Headers.TryGetValue(TestRateLimitPartitionHeader, out var partition)
            && !string.IsNullOrWhiteSpace(partition))
        {
            return $"test:{partition}";
        }

        return $"ip:{context.Connection.RemoteIpAddress?.ToString() ?? "global"}";
    }

    private static async ValueTask OnRateLimitRejected(OnRejectedContext context, CancellationToken cancellationToken)
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = ProblemJsonContentType;

        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter = Math.Ceiling(retryAfter.TotalSeconds)
                .ToString(CultureInfo.InvariantCulture);
        }

        var traceId = ResolveTraceId(context.HttpContext);
        var payload = new
        {
            type = "https://questify.local/errors/rate_limit_exceeded",
            title = "Limite de requisições excedido",
            status = StatusCodes.Status429TooManyRequests,
            detail = "Limite de requisições excedido.",
            code = "rate_limit_exceeded",
            traceId
        };

        await JsonSerializer.SerializeAsync(context.HttpContext.Response.Body, payload, JsonOptions, cancellationToken);
    }

    private static string ResolveTraceId(HttpContext context)
    {
        if (context.Items.TryGetValue(TraceIdItemKey, out var value)
            && value is string traceId
            && !string.IsNullOrWhiteSpace(traceId))
        {
            return traceId;
        }

        return context.TraceIdentifier;
    }

    private static string ResolveAiEvaluationPartitionKey(HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? context.User.FindFirstValue("sub")
                ?? context.User.Identity.Name;

            if (!string.IsNullOrWhiteSpace(userId))
            {
                return $"user:{userId}";
            }
        }

        return ResolveAiEvaluationIpPartitionKey(context);
    }

    private static string ResolveAiEvaluationIpPartitionKey(HttpContext context) =>
        $"ip:{context.Connection.RemoteIpAddress?.ToString() ?? "anonymous"}";

    private static void ConfigureSwagger(IServiceCollection services, IHostEnvironment environment)
    {
        if (environment.IsProduction())
        {
            return;
        }

        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.AddSecurityDefinition("Bearer", CreateBearerSecurityScheme());
            options.AddSecurityRequirement(CreateBearerSecurityRequirement());
        });
    }

    private static OpenApiSecurityScheme CreateBearerSecurityScheme() =>
        new()
        {
            Name = "Authorization",
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "JWT Authorization header using the Bearer scheme."
        };

    private static OpenApiSecurityRequirement CreateBearerSecurityRequirement() =>
        new()
        {
            {
                new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference
                    {
                        Type = ReferenceType.SecurityScheme,
                        Id = "Bearer"
                    }
                },
                Array.Empty<string>()
            }
        };
}
