using Microsoft.Extensions.DependencyInjection;
using Questify.Application.UseCases.Users;

namespace Questify.Application;

public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<RegisterUserUseCase>();
        services.AddScoped<LoginUseCase>();
        services.AddScoped<GetCurrentUserProfileUseCase>();
        services.AddScoped<UpdateCurrentUserProfileUseCase>();
        services.AddScoped<GetCurrentUserProgressUseCase>();

        return services;
    }
}
