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
    IActivityRepository repository,
    IActivityEvaluationService evaluationService,
    IUnitOfWork unitOfWork,
    GroupActivityAccessService accessService,
    TimeProvider timeProvider)
{
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters")]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1502")]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506")]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Major Code Smell", "S138")]
    public async Task<ActivityResponse> ExecuteAsync(
        Guid groupId,
        Guid activityId,
        UpdateActivityCommand command,
        CancellationToken cancellationToken)
    {
        EnsureAuthenticated();
        ArgumentNullException.ThrowIfNull(command);

        var access = await accessService.ResolveAsync(groupId, currentUser.UserId, requireLeader: true);
        var activity = await repository.FindGroupActivityForLeaderAsync(
            groupId, activityId, currentUser.UserId, cancellationToken)
            ?? throw new NotFoundException("activity_not_found", "Atividade não encontrada.");
        if (activity.Status == ActivityStatus.Archived)
        {
            throw new Domain.Exceptions.DomainException(
                "activity_archived", "Atividades arquivadas não podem ser atualizadas.");
        }

        var now = timeProvider.GetUtcNow();
        var today = LocalDateCalculator.GetDate(timeProvider, access.Group.TimeZoneId);
        var normalized = Normalize(command, today);
        var latest = await repository.FindLatestEvaluationForActivityAsync(activityId, cancellationToken);
        var criteriaVersion = latest?.CriteriaVersion ?? "v1";
        var inputHash = ActivityInputHashCalculator.Calculate(new ActivityInputHashData(
            normalized.Title, normalized.Description, normalized.Category,
            normalized.EstimatedDurationMinutes, normalized.Weight, normalized.Difficulty,
            criteriaVersion));
        var recurrence = normalized.Recurrence.ToRule(today);
        var relevantChanged = activity.Title != normalized.Title
            || activity.Description != normalized.Description
            || activity.Category != normalized.Category
            || activity.EstimatedDurationMinutes != normalized.EstimatedDurationMinutes
            || activity.Weight.Value != normalized.Weight
            || activity.Difficulty.Value != normalized.Difficulty;
        var recurrenceChanged = !activity.RecurrenceRule.Equals(recurrence);

        if (!relevantChanged && !recurrenceChanged)
        {
            return ActivityUseCaseSupport.Map(activity);
        }

        if (relevantChanged && (latest is null || latest.InputHash != inputHash))
        {
            var result = await evaluationService.EvaluateAsync(
                new ActivityEvaluationRequest(
                    normalized.Title, normalized.Description, normalized.Category,
                    normalized.EstimatedDurationMinutes, normalized.Weight, normalized.Difficulty),
                cancellationToken);
            var evaluation = BuildEvaluation(normalized, result, recurrence, now);
            Activity? updatedActivity = null;
            await unitOfWork.ExecuteInTransactionAsync(async token =>
            {
                await repository.LockGroupAsync(groupId, token);
                var lockedAccess = await accessService.ResolveAsync(groupId, currentUser.UserId, requireLeader: true);
                var lockedActivity = await repository.FindGroupActivityForLeaderForUpdateAsync(
                    groupId, activityId, currentUser.UserId, token)
                    ?? throw new NotFoundException("activity_not_found", "Atividade não encontrada.");
                if (lockedActivity.Status == ActivityStatus.Archived)
                {
                    throw new Domain.Exceptions.DomainException(
                        "activity_archived", "Atividades arquivadas não podem ser atualizadas.");
                }

                var lockedToday = LocalDateCalculator.GetDate(timeProvider, lockedAccess.Group.TimeZoneId);
                var lockedNormalized = Normalize(command, lockedToday);
                var lockedRecurrence = lockedNormalized.Recurrence.ToRule(lockedToday);
                lockedActivity.Update(
                    BuildDraft(lockedActivity, lockedNormalized, result.RecommendedWeight,
                        result.RecommendedDifficulty,
                        XpCalculator.Calculate(Weight.Create(result.RecommendedWeight),
                            Difficulty.Create(result.RecommendedDifficulty), lockedRecurrence),
                        lockedRecurrence),
                    now);
                await repository.AddEvaluationAsync(lockedActivity.Id,
                    BuildEvaluation(lockedNormalized, result, lockedRecurrence, now), token);
                updatedActivity = lockedActivity;
            }, cancellationToken);
            return ActivityUseCaseSupport.Map(updatedActivity!, ActivityUseCaseSupport.Map(evaluation));
        }

        var xp = XpCalculator.Calculate(activity.Weight, activity.Difficulty, recurrence);
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            await repository.LockGroupAsync(groupId, token);
            var lockedAccess = await accessService.ResolveAsync(groupId, currentUser.UserId, requireLeader: true);
            var lockedActivity = await repository.FindGroupActivityForLeaderForUpdateAsync(
                groupId, activityId, currentUser.UserId, token)
                ?? throw new NotFoundException("activity_not_found", "Atividade não encontrada.");
            if (lockedActivity.Status == ActivityStatus.Archived)
            {
                throw new Domain.Exceptions.DomainException(
                    "activity_archived", "Atividades arquivadas não podem ser atualizadas.");
            }

            var lockedToday = LocalDateCalculator.GetDate(timeProvider, lockedAccess.Group.TimeZoneId);
            var lockedNormalized = Normalize(command, lockedToday) with
            {
                Weight = lockedActivity.Weight.Value,
                Difficulty = lockedActivity.Difficulty.Value
            };
            var lockedRecurrence = lockedNormalized.Recurrence.ToRule(lockedToday);
            lockedActivity.Update(
                BuildDraft(lockedActivity, lockedNormalized, lockedActivity.Weight.Value,
                    lockedActivity.Difficulty.Value,
                    XpCalculator.Calculate(lockedActivity.Weight, lockedActivity.Difficulty, lockedRecurrence),
                    lockedRecurrence),
                now);
            activity = lockedActivity;
        }, cancellationToken);
        return ActivityUseCaseSupport.Map(activity);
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

