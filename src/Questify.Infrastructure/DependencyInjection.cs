using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Questify.Application.Abstractions;
using Questify.Application.Options;
using Questify.Domain.Interfaces;
using Questify.Infrastructure.Authentication;
using Questify.Infrastructure.Data;
using Questify.Infrastructure.Events;
using Questify.Infrastructure.Repositories;
using Questify.Infrastructure.AI;
using Questify.Infrastructure.Queries;

namespace Questify.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Connection string 'Default' was not found.");

        ConfigureDatabase(services, connectionString);

        ConfigureApplicationServices(services, configuration);
        ConfigureAuthentication(services, configuration);
        ConfigureAiEvaluator(services, configuration);

        return services;
    }

    private static void ConfigureApplicationServices(
        IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        var groupLimitsOptions = new GroupLimitsOptions();
        configuration.GetSection("Limits").Bind(groupLimitsOptions);
        groupLimitsOptions.Validate();
        services.AddSingleton(groupLimitsOptions);
        services.AddScoped<IEventDispatcher, InProcessEventDispatcher>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IGroupRepository, GroupRepository>();
        services.AddScoped<IGroupMemberRepository, GroupMemberRepository>();
        services.AddScoped<IGroupInvitationRepository, GroupInvitationRepository>();
        services.AddScoped<IActivityRepository, ActivityRepository>();
        services.AddScoped<ICompletionRepository, CompletionRepository>();
        services.AddScoped<IProgressRepository, ProgressRepository>();
        services.AddScoped<IXpTransactionRepository, XpTransactionRepository>();
        services.AddScoped<ICompletionQueries, CompletionQueries>();
        services.AddScoped<IXpTransactionQueries, XpTransactionQueries>();
        services.AddScoped<IAgendaQueries, AgendaQueries>();
        services.AddScoped<IGroupActivityCompletionQueries, GroupActivityCompletionQueries>();
    }

    private static void ConfigureAuthentication(
        IServiceCollection services,
        IConfiguration configuration)
    {
        var jwtTokenConfiguration = JwtTokenConfiguration.FromConfiguration(configuration);
        services.AddSingleton(jwtTokenConfiguration);
        services.AddScoped<ITokenService>(provider =>
            new JwtTokenService(
                provider.GetRequiredService<JwtTokenConfiguration>(),
                provider.GetService<TimeProvider>() ?? TimeProvider.System));
        services.AddScoped<IPasswordHasher, PasswordHasher>();
    }

    private static void ConfigureAiEvaluator(
        IServiceCollection services,
        IConfiguration configuration)
    {
        var aiOptions = AiOptions.FromConfiguration(configuration);
        services.AddSingleton(aiOptions);
        ConfigureActivityEvaluator(services, aiOptions);
    }

    private static void ConfigureActivityEvaluator(IServiceCollection services, AiOptions aiOptions)
    {
        if (string.Equals(aiOptions.Provider, "Anthropic", StringComparison.OrdinalIgnoreCase))
        {
            services.AddHttpClient<AnthropicActivityEvaluator>((provider, client) =>
            {
                client.BaseAddress = new Uri(provider.GetRequiredService<AiOptions>().BaseUrl);
                client.Timeout = Timeout.InfiniteTimeSpan;
            });
            services.AddScoped<IActivityEvaluator>(provider =>
                provider.GetRequiredService<AnthropicActivityEvaluator>());
            return;
        }

        services.AddScoped<IActivityEvaluator, FakeActivityEvaluator>();
    }

    private static void ConfigureDatabase(IServiceCollection services, string connectionString) =>
        services.AddDbContext<QuestifyDbContext>(options =>
            options
                .UseNpgsql(
                    connectionString,
                    npgsqlOptions =>
                        npgsqlOptions.MigrationsAssembly(typeof(QuestifyDbContext).Assembly.FullName))
                .UseSnakeCaseNamingConvention());

    public static async Task ApplyDatabaseMigrationsAsync(
        this IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default)
    {
        using var scope = serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        await dbContext.Database.MigrateAsync(cancellationToken);
    }
}
