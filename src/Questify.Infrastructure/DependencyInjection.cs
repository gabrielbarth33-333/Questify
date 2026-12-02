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

        services.AddDbContext<QuestifyDbContext>(options =>
            options
                .UseNpgsql(
                    connectionString,
                    npgsqlOptions =>
                        npgsqlOptions.MigrationsAssembly(typeof(QuestifyDbContext).Assembly.FullName))
                .UseSnakeCaseNamingConvention());

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IActivityRepository, ActivityRepository>();
        services.AddScoped<IActivityEvaluator, FakeActivityEvaluator>();
        services.AddScoped<IPasswordHasher, PasswordHasher>();
        services.AddSingleton(jwtTokenConfiguration);
        services.AddScoped<ITokenService>(provider =>
            new JwtTokenService(
                provider.GetRequiredService<JwtTokenConfiguration>(),
                provider.GetService<TimeProvider>() ?? TimeProvider.System));

        return services;
    }

    public static async Task ApplyDatabaseMigrationsAsync(
        this IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default)
    {
        using var scope = serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<QuestifyDbContext>();
        await dbContext.Database.MigrateAsync(cancellationToken);
    }
}
