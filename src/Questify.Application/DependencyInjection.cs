using Microsoft.Extensions.DependencyInjection;
using Questify.Application.Abstractions;
using Questify.Application.UseCases.Activities;
using Questify.Application.UseCases.Users;
using Questify.Application.Validators;
using Questify.Application.Services;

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
        services.AddScoped<GetCompletionHistoryUseCase>();
        services.AddScoped<GetXpTransactionHistoryUseCase>();
        services.AddScoped<GetAgendaUseCase>();
        services.AddScoped<UserHistoryUseCases>();
        services.AddScoped<CreateActivityUseCase>();
        services.AddScoped<ListActivitiesUseCase>();
        services.AddScoped<GetActivityUseCase>();
        services.AddScoped<UpdateActivityUseCase>();
        services.AddScoped<ArchiveActivityUseCase>();
        services.AddScoped<GetActivityEvaluationsUseCase>();
        services.AddScoped<GetActivityOccurrencesUseCase>();
        services.AddScoped<CompletionPreparation>();
        services.AddScoped<CompletionClock>();
        services.AddScoped<CompletionPersistence>();
        services.AddScoped<CompletionRetryService>();
        services.AddScoped<CompleteOccurrenceUseCase>();
        services.AddScoped<ActivityUpdateServices>();
        services.AddScoped<ActivityManagementUseCases>();
        services.AddScoped<IActivityEvaluationService, ActivityEvaluationService>();
        services.AddSingleton<ActivityEvaluationResultValidator>();
        services.AddSingleton<IActivityEvaluationResultValidator>(
            serviceProvider => serviceProvider.GetRequiredService<ActivityEvaluationResultValidator>());

        return services;
    }
}
