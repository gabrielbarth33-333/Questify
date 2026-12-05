using Microsoft.Extensions.DependencyInjection;
using Questify.Application.Abstractions;
using Questify.Application.UseCases.Activities;
using Questify.Application.UseCases.Groups;
using Questify.Application.UseCases.Users;
using Questify.Application.Validators;
using Questify.Application.Services;

namespace Questify.Application;

public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        RegisterUserServices(services);
        RegisterActivityServices(services);
        RegisterGroupServices(services);
        return services;
    }

    private static void RegisterUserServices(IServiceCollection services)
    {
        services.AddScoped<RegisterUserUseCase>();
        services.AddScoped<LoginUseCase>();
        services.AddScoped<GetCurrentUserProfileUseCase>();
        services.AddScoped<UpdateCurrentUserProfileUseCase>();
        services.AddScoped<GetCurrentUserProgressUseCase>();
        services.AddScoped<GetCompletionHistoryUseCase>();
        services.AddScoped<GetXpTransactionHistoryUseCase>();
        services.AddScoped<GetAgendaUseCase>();
        services.AddScoped<UserHistoryUseCases>();
    }

    private static void RegisterActivityServices(IServiceCollection services)
    {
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
    }

    private static void RegisterGroupServices(IServiceCollection services)
    {
        services.AddScoped<GroupAccessService>();
        services.AddScoped<GroupActivityAccessService>();
        services.AddScoped<GroupReadUseCases>();
        services.AddScoped<GroupWriteUseCases>();
        services.AddScoped<GroupInvitationUseCases>();
        services.AddScoped<CreateGroupUseCase>();
        services.AddScoped<GetGroupUseCase>();
        services.AddScoped<ListGroupsUseCase>();
        services.AddScoped<UpdateGroupUseCase>();
        services.AddScoped<ArchiveGroupUseCase>();
        services.AddScoped<ListGroupMembersUseCase>();
        services.AddScoped<RemoveGroupMemberUseCase>();
        services.AddScoped<LeaveGroupUseCase>();
        services.AddScoped<SendGroupInvitationUseCase>();
        services.AddScoped<ListSentInvitationsUseCase>();
        services.AddScoped<CancelGroupInvitationUseCase>();
        services.AddScoped<ListReceivedInvitationsUseCase>();
        services.AddScoped<AcceptGroupInvitationUseCase>();
        services.AddScoped<GroupAcceptanceServices>();
        services.AddScoped<DeclineGroupInvitationUseCase>();
        services.AddScoped<GroupInvitationMutationServices>();
        services.AddScoped<GroupInvitationServices>();
        services.AddScoped<GroupCreationSettings>();
        services.AddScoped<GroupCreationServices>();
        services.AddScoped<IActivityEvaluationService, ActivityEvaluationService>();
        RegisterGroupActivityServices(services);
        services.AddSingleton<ActivityEvaluationResultValidator>();
        services.AddSingleton<IActivityEvaluationResultValidator>(
            serviceProvider => serviceProvider.GetRequiredService<ActivityEvaluationResultValidator>());

    }

    private static void RegisterGroupActivityServices(IServiceCollection services)
    {
        services.AddScoped<GroupActivityCreationContext>();
        services.AddScoped<CreateGroupActivityUseCase>();
        services.AddScoped<ListGroupActivitiesUseCase>();
        services.AddScoped<UpdateGroupActivityUseCase>();
        services.AddScoped<ArchiveGroupActivityUseCase>();
        services.AddScoped<GroupActivityManagementUseCases>();
        services.AddScoped<GroupActivityUpdateDependencies>();
    }
}
