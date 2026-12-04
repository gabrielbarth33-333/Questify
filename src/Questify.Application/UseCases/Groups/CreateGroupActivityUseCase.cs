using System.Diagnostics.CodeAnalysis;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.Options;
using Questify.Application.Validators;
using Questify.Domain.Entities;
using Questify.Domain.Services;
using Questify.Domain.ValueObjects;
using EvaluationResult = Questify.Application.DTOs.ActivityEvaluationResult;

namespace Questify.Application.UseCases.Groups;

[SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
    Justification = "Use case dependencies are explicit by design.")]
public sealed class CreateGroupActivityUseCase(
    IActivityRepository repository,
    IActivityEvaluationService evaluationService,
    IUnitOfWork unitOfWork,
    GroupActivityAccessService accessService,
    GroupActivityCreationContext context)
{
    public async Task<ActivityResponse> ExecuteAsync(
        Guid groupId,
        CreateActivityCommand command,
        CancellationToken cancellationToken)
    {
        if (!context.CurrentUser.IsAuthenticated || context.CurrentUser.UserId == Guid.Empty)
        {
            throw new UnauthorizedException("unauthorized", "Autenticação obrigatória.");
        }

        var access = await accessService.ResolveAsync(groupId, context.CurrentUser.UserId, requireLeader: true);
        var now = context.TimeProvider.GetUtcNow();
        var today = GetLocalDate(access.Group.TimeZoneId, now);
        var normalized = new ActivityRequestValidator(today).ValidateAndNormalize(command);

        var evaluationRequest = new ActivityEvaluationRequest(
            normalized.Title, normalized.Description, normalized.Category,
            normalized.EstimatedDurationMinutes, normalized.Weight, normalized.Difficulty);
        var result = await evaluationService.EvaluateAsync(evaluationRequest, cancellationToken);
        var (activity, evaluation) = await PersistAsync(
            groupId,
            command,
            result,
            now,
            cancellationToken);

        return Activities.ActivityUseCaseSupport.Map(activity, Activities.ActivityUseCaseSupport.Map(evaluation));
    }

    private async Task<(Activity Activity, ActivityEvaluation Evaluation)> PersistAsync(
        Guid groupId,
        CreateActivityCommand command,
        EvaluationResult result,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        Activity activity = null!;
        ActivityEvaluation evaluation = null!;
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            await repository.LockGroupAsync(groupId, token);
            var lockedAccess = await accessService.ResolveAsync(
                groupId,
                context.CurrentUser.UserId,
                requireLeader: true);
            var lockedToday = GetLocalDate(lockedAccess.Group.TimeZoneId, now);
            var lockedNormalized = new ActivityRequestValidator(lockedToday)
                .ValidateAndNormalize(command);

            if (await repository.CountActiveByGroupAsync(groupId, token) >= context.Limits.MaxActiveActivitiesPerGroup)
            {
                throw new ConflictException("activity_limit_reached", "Limite de atividades ativas do grupo atingido.");
            }

            (activity, evaluation) = BuildEntities(groupId, lockedNormalized, result, now, lockedToday);
            await repository.AddAsync(activity, evaluation, token);
        }, cancellationToken);
        return (activity, evaluation);
    }

    private static DateOnly GetLocalDate(string timeZoneId, DateTimeOffset now)
    {
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, timeZone).DateTime);
    }

    private (Activity Activity, ActivityEvaluation Evaluation) BuildEntities(
        Guid groupId,
        CreateActivityCommand command,
        EvaluationResult result,
        DateTimeOffset now,
        DateOnly today)
    {
        var recurrence = command.Recurrence.ToRule(today);
        var acceptedWeight = Weight.Create(result.RecommendedWeight);
        var acceptedDifficulty = Difficulty.Create(result.RecommendedDifficulty);
        var xp = XpCalculator.Calculate(acceptedWeight, acceptedDifficulty, recurrence);
        var activity = Activity.Create(
            ActivityDraft.ForGroup(
                groupId,
                context.CurrentUser.UserId,
                new ActivityDetails(command.Title, command.Description, command.Category,
                    acceptedWeight, acceptedDifficulty),
                new ActivitySchedule(command.EstimatedDurationMinutes, xp, recurrence)),
            now);
        var evaluation = ActivityEvaluation.Create(
            new ActivityEvaluationDraft(
                new ActivityEvaluationValues(command.Weight, command.Difficulty,
                    result.RecommendedWeight, result.RecommendedDifficulty,
                    command.Weight != result.RecommendedWeight || command.Difficulty != result.RecommendedDifficulty),
                new ActivityEvaluationMetadata(result.Justification, result.Confidence, result.Provider,
                    result.ModelId, result.CriteriaVersion),
                new Domain.Entities.ActivityEvaluationResult(
                    ActivityInputHashCalculator.Calculate(new ActivityInputHashData(
                        command.Title, command.Description, command.Category,
                        command.EstimatedDurationMinutes, command.Weight, command.Difficulty,
                        result.CriteriaVersion)), xp)),
            now);
        return (activity, evaluation);
    }
}
