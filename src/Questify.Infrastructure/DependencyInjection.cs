using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Questify.Application.Abstractions;
using Questify.Domain.Interfaces;
using Questify.Infrastructure.Authentication;
using Questify.Infrastructure.Data;
using Questify.Infrastructure.Repositories;
using Questify.Infrastructure.AI;

namespace Questify.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var jwtTokenConfiguration = JwtTokenConfiguration.FromConfiguration(configuration);
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Connection string 'Default' was not found.");

        ConfigureDatabase(services, connectionString);

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IActivityRepository, ActivityRepository>();
        var aiOptions = AiOptions.FromConfiguration(configuration);
        services.AddSingleton(aiOptions);
        if (string.Equals(aiOptions.Provider, "Anthropic", StringComparison.OrdinalIgnoreCase))
        {
            services.AddHttpClient<AnthropicActivityEvaluator>((provider, client) =>
            {
                client.BaseAddress = new Uri(provider.GetRequiredService<AiOptions>().BaseUrl);
                client.Timeout = TimeSpan.FromSeconds(provider.GetRequiredService<AiOptions>().TimeoutSeconds);
            });
            services.AddScoped<IActivityEvaluator>(provider =>
                provider.GetRequiredService<AnthropicActivityEvaluator>());
        }
        else
        {
            services.AddScoped<IActivityEvaluator, FakeActivityEvaluator>();
        }
        services.AddScoped<IPasswordHasher, PasswordHasher>();
        services.AddSingleton(jwtTokenConfiguration);
        services.AddScoped<ITokenService>(provider =>
            new JwtTokenService(
                provider.GetRequiredService<JwtTokenConfiguration>(),
                provider.GetService<TimeProvider>() ?? TimeProvider.System));

        return services;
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
