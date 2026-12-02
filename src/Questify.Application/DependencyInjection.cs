using Microsoft.Extensions.DependencyInjection;
using Questify.Application.UseCases.Activities;
using Questify.Application.UseCases.Users;
using Questify.Application.Validators;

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
        services.AddScoped<CreateActivityUseCase>();
        services.AddSingleton<ActivityEvaluationResultValidator>();
        services.AddSingleton<IActivityEvaluationResultValidator>(
            serviceProvider => serviceProvider.GetRequiredService<ActivityEvaluationResultValidator>());

        return services;
    }
}
