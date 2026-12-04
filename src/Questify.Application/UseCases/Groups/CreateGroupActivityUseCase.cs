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
    ICurrentUser currentUser,
    IActivityRepository repository,
    IActivityEvaluationService evaluationService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    GroupLimitsOptions limits,
    GroupActivityAccessService accessService)
{
    public async Task<ActivityResponse> ExecuteAsync(
        Guid groupId,
        CreateActivityCommand command,
        CancellationToken cancellationToken)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId == Guid.Empty)
        {
            throw new UnauthorizedException("unauthorized", "Autenticação obrigatória.");
        }

        var access = await accessService.ResolveAsync(groupId, currentUser.UserId, requireLeader: true);
        var now = timeProvider.GetUtcNow();
        var today = GetLocalDate(access.Group.TimeZoneId, now);
        var normalized = new ActivityRequestValidator(today).ValidateAndNormalize(command);

        var evaluationRequest = new ActivityEvaluationRequest(
            normalized.Title, normalized.Description, normalized.Category,
            normalized.EstimatedDurationMinutes, normalized.Weight, normalized.Difficulty);
        var result = await evaluationService.EvaluateAsync(evaluationRequest, cancellationToken);
        var (activity, evaluation) = BuildEntities(groupId, normalized, result, now, today);

        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            await repository.LockGroupAsync(groupId, token);
            if (await repository.CountActiveByGroupAsync(groupId, token) >= limits.MaxActiveActivitiesPerGroup)
            {
                throw new ConflictException("activity_limit_reached", "Limite de atividades ativas do grupo atingido.");
            }

            await repository.AddAsync(activity, evaluation, token);
        }, cancellationToken);

        return Activities.ActivityUseCaseSupport.Map(activity, Activities.ActivityUseCaseSupport.Map(evaluation));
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
                currentUser.UserId,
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
