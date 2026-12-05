using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.Services;
using Questify.Application.UseCases.Activities;
using Questify.Application.Validators;
using Questify.Domain.Entities;
using Questify.Domain.Services;
using Questify.Domain.ValueObjects;
using EvaluationResult = Questify.Application.DTOs.ActivityEvaluationResult;
using DomainEvaluationResult = Questify.Domain.Entities.ActivityEvaluationResult;

namespace Questify.Application.UseCases.Groups;

[System.Diagnostics.CodeAnalysis.SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters")]
public sealed class UpdateGroupActivityUseCase(
    ICurrentUser currentUser,
    GroupActivityUpdateDependencies dependencies,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters")]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1502")]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506")]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Major Code Smell", "S138")]
    public async Task<ActivityResponse> ExecuteAsync(
        GroupActivityUpdateRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var groupId = request.GroupId;
        var activityId = request.ActivityId;
        var command = request.Command;
        EnsureAuthenticated();
        ArgumentNullException.ThrowIfNull(command);
        if (command.Recurrence is null)
        {
            throw new ValidationException("validation_error", "A recorrência é obrigatória.");
        }

        var now = timeProvider.GetUtcNow();
        Activity? activity = null;
        ActivityEvaluation? evaluation = null;
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            await dependencies.Repository.LockGroupAsync(groupId, token);
            var lockedAccess = await dependencies.AccessService.ResolveAsync(
                groupId, currentUser.UserId, requireLeader: true);
            activity = await dependencies.Repository.FindGroupActivityForLeaderForUpdateAsync(
                groupId, activityId, currentUser.UserId, token)
                ?? throw new NotFoundException("activity_not_found", "Atividade não encontrada.");
            if (activity.Status == ActivityStatus.Archived)
            {
                throw new Domain.Exceptions.DomainException(
                    "activity_archived", "Atividades arquivadas não podem ser atualizadas.");
            }

            var lockedToday = LocalDateCalculator.GetDate(timeProvider, lockedAccess.Group.TimeZoneId);
            var lockedNormalized = Normalize(command, lockedToday);
            var latest = await dependencies.Repository.FindLatestEvaluationForActivityAsync(activityId, token);
            var criteriaVersion = latest?.CriteriaVersion ?? "v1";
            var inputHash = ActivityInputHashCalculator.Calculate(new ActivityInputHashData(
                lockedNormalized.Title, lockedNormalized.Description, lockedNormalized.Category,
                lockedNormalized.EstimatedDurationMinutes, lockedNormalized.Weight, lockedNormalized.Difficulty,
                criteriaVersion));
            var lockedRecurrence = lockedNormalized.Recurrence.ToRule(lockedToday);
            var relevantChanged = activity.Title != lockedNormalized.Title
                || activity.Description != lockedNormalized.Description
                || activity.Category != lockedNormalized.Category
                || activity.EstimatedDurationMinutes != lockedNormalized.EstimatedDurationMinutes
                || activity.Weight.Value != lockedNormalized.Weight
                || activity.Difficulty.Value != lockedNormalized.Difficulty;
            var recurrenceChanged = !activity.RecurrenceRule.Equals(lockedRecurrence);

            if (!relevantChanged && !recurrenceChanged)
            {
                return;
            }

            if (relevantChanged && (latest is null || latest.InputHash != inputHash))
            {
                var result = await dependencies.EvaluationService.EvaluateAsync(
                    new ActivityEvaluationRequest(
                        lockedNormalized.Title, lockedNormalized.Description, lockedNormalized.Category,
                        lockedNormalized.EstimatedDurationMinutes, lockedNormalized.Weight, lockedNormalized.Difficulty),
                    token);
                evaluation = BuildEvaluation(lockedNormalized, result, lockedRecurrence, now);
                activity.Update(
                    BuildDraft(activity, lockedNormalized, result.RecommendedWeight,
                        result.RecommendedDifficulty, evaluation.XpRewardCalculated, lockedRecurrence),
                    now);
                await dependencies.Repository.AddEvaluationAsync(activity.Id, evaluation, token);
                return;
            }

            activity.Update(
                BuildDraft(activity, lockedNormalized, activity.Weight.Value, activity.Difficulty.Value,
                    XpCalculator.Calculate(activity.Weight, activity.Difficulty, lockedRecurrence), lockedRecurrence),
                now);
        }, cancellationToken);
        return ActivityUseCaseSupport.Map(activity!, evaluation is null ? null : ActivityUseCaseSupport.Map(evaluation));
    }

    private void EnsureAuthenticated()
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId == Guid.Empty)
        {
            throw new UnauthorizedException("unauthorized", "Autenticação obrigatória.");
        }

    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters")]
    private static CreateActivityCommand Normalize(UpdateActivityCommand command, DateOnly today)
    {
        var tomorrow = today.AddDays(1);
        return new CreateActivityCommand(
            command.Title, command.Description, command.Category,
            command.EstimatedDurationMinutes, command.Weight, command.Difficulty,
            command.Recurrence with
            {
                StartDate = command.Recurrence.StartDate < tomorrow
                    ? tomorrow
                    : command.Recurrence.StartDate
            }) is var normalized
            ? new ActivityRequestValidator(today).ValidateAndNormalize(normalized)
            : throw new InvalidOperationException();
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters")]
    private static ActivityDraft BuildDraft(
        Activity activity,
        CreateActivityCommand command,
        int acceptedWeight,
        int acceptedDifficulty,
        int xp,
        RecurrenceRule recurrence) =>
        new(
            new ActivityIdentity(null, activity.CreatedByUserId, activity.GroupId),
            new ActivityDetails(command.Title, command.Description, command.Category,
                Weight.Create(acceptedWeight), Difficulty.Create(acceptedDifficulty)),
            new ActivitySchedule(command.EstimatedDurationMinutes, xp, recurrence));

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters")]
    private static ActivityEvaluation BuildEvaluation(
        CreateActivityCommand command,
        EvaluationResult result,
        RecurrenceRule recurrence,
        DateTimeOffset now)
    {
        var xp = XpCalculator.Calculate(Weight.Create(result.RecommendedWeight),
            Difficulty.Create(result.RecommendedDifficulty), recurrence);
        return ActivityEvaluation.Create(
            new ActivityEvaluationDraft(
                new ActivityEvaluationValues(command.Weight, command.Difficulty,
                    result.RecommendedWeight, result.RecommendedDifficulty,
                    command.Weight != result.RecommendedWeight || command.Difficulty != result.RecommendedDifficulty),
                new ActivityEvaluationMetadata(result.Justification, result.Confidence, result.Provider,
                    result.ModelId, result.CriteriaVersion),
                new DomainEvaluationResult(
                    ActivityInputHashCalculator.Calculate(new ActivityInputHashData(
                        command.Title, command.Description, command.Category,
                        command.EstimatedDurationMinutes, command.Weight, command.Difficulty,
                        result.CriteriaVersion)), xp)),
            now);
    }

}

public sealed class GroupActivityUpdateDependencies(
    IActivityRepository repository,
    IActivityEvaluationService evaluationService,
    GroupActivityAccessService accessService)
{
    public IActivityRepository Repository { get; } = repository;
    public IActivityEvaluationService EvaluationService { get; } = evaluationService;
    public GroupActivityAccessService AccessService { get; } = accessService;
}
