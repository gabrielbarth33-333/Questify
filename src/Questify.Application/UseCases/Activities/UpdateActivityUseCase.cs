using System.Diagnostics.CodeAnalysis;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Domain.Entities;
using Questify.Domain.Interfaces;
using Questify.Domain.Services;
using Questify.Domain.ValueObjects;
using Questify.Application.Validators;
using EvaluationResult = Questify.Application.DTOs.ActivityEvaluationResult;
using DomainEvaluationResult = Questify.Domain.Entities.ActivityEvaluationResult;

namespace Questify.Application.UseCases.Activities;

[SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
    Justification = "Use case dependencies are explicit by design.")]
public sealed class UpdateActivityUseCase(
    ICurrentUser currentUser,
    IActivityRepository repository,
    ActivityUpdateServices services,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    [SuppressMessage("Maintainability", "CA1502:Avoid excessive complexity",
        Justification = "The update contract has three deliberately exclusive persistence paths.")]
    [SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling",
        Justification = "The use case coordinates the approved domain and evaluation contracts.")]
    [SuppressMessage("Major Code Smell", "S138:Methods should not be too long",
        Justification = "The orchestration is kept in one transaction boundary.")]
    public async Task<ActivityResponse> ExecuteAsync(
        Guid activityId,
        UpdateActivityCommand command,
        CancellationToken cancellationToken)
    {
        ActivityUseCaseSupport.EnsureAuthenticated(currentUser);
        ArgumentNullException.ThrowIfNull(command);

        var activity = await repository.FindOwnedByIdAsync(currentUser.UserId, activityId, cancellationToken)
            ?? throw new NotFoundException("activity_not_found", "Atividade não encontrada.");
        var now = timeProvider.GetUtcNow();
        if (activity.Status == ActivityStatus.Archived)
        {
            throw new Domain.Exceptions.DomainException(
                "activity_archived",
                "Atividades arquivadas não podem ser atualizadas.");
        }

        var user = await services.UserRepository.FindByIdAsync(currentUser.UserId, cancellationToken)
            ?? throw new NotFoundException("user_not_found", "Usuário não encontrado.");
        var localToday = LocalDateCalculator.GetDate(timeProvider, user.TimeZoneId);
        if (command.Recurrence is null)
        {
            throw new ValidationException("validation_error", "A recorrência é obrigatória.");
        }

        var normalized = NormalizeRecurrence(command, localToday.AddDays(1), localToday);
        normalized = new ActivityRequestValidator(localToday).ValidateAndNormalize(normalized);
        var latest = await repository.FindLatestEvaluationAsync(
            currentUser.UserId,
            activityId,
            cancellationToken);
        var criteriaVersion = latest?.CriteriaVersion ?? "v1";
        var inputHash = ActivityInputHashCalculator.Calculate(new ActivityInputHashData(
            normalized.Title,
            normalized.Description,
            normalized.Category,
            normalized.EstimatedDurationMinutes,
            normalized.Weight,
            normalized.Difficulty,
            criteriaVersion));
        var recurrence = normalized.Recurrence.ToRule(localToday);
        var relevantChanged = !string.Equals(activity.Title, normalized.Title, StringComparison.Ordinal)
            || !string.Equals(activity.Description, normalized.Description, StringComparison.Ordinal)
            || activity.Category != normalized.Category
            || activity.EstimatedDurationMinutes != normalized.EstimatedDurationMinutes
            || activity.Weight.Value != normalized.Weight
            || activity.Difficulty.Value != normalized.Difficulty;
        var recurrenceChanged = !activity.RecurrenceRule.Equals(recurrence);

        if (!relevantChanged && !recurrenceChanged)
        {
            return ActivityUseCaseSupport.Map(activity);
        }

        if (relevantChanged && (latest is null || !string.Equals(latest.InputHash, inputHash, StringComparison.Ordinal)))
        {
            var result = await services.EvaluationService.EvaluateAsync(
                new ActivityEvaluationRequest(
                    normalized.Title,
                    normalized.Description,
                    normalized.Category,
                    normalized.EstimatedDurationMinutes,
                    normalized.Weight,
                    normalized.Difficulty),
                cancellationToken);
            var evaluation = BuildEvaluation(normalized, result, recurrence, now);
            await unitOfWork.ExecuteInTransactionAsync(
                _ =>
                {
                    activity.Update(
                        BuildDraft(
                            activity,
                            normalized,
                            result.RecommendedWeight,
                            result.RecommendedDifficulty,
                            evaluation.XpRewardCalculated,
                            recurrence),
                        now);
                    return AddEvaluationAsync(activity.Id, evaluation, cancellationToken);
                },
                cancellationToken);
            return ActivityUseCaseSupport.Map(activity, ActivityUseCaseSupport.Map(evaluation));
        }

        var xp = XpCalculator.Calculate(activity.Weight, activity.Difficulty, recurrence);
        await unitOfWork.ExecuteInTransactionAsync(
            _ =>
            {
                var unchangedRatings = normalized with
                {
                    Weight = activity.Weight.Value,
                    Difficulty = activity.Difficulty.Value
                };
                activity.Update(BuildDraft(activity, unchangedRatings, activity.Weight.Value, activity.Difficulty.Value, xp, recurrence), now);
                return Task.CompletedTask;
            },
            cancellationToken);
        return ActivityUseCaseSupport.Map(activity);
    }

    private Task AddEvaluationAsync(
        Guid activityId,
        ActivityEvaluation evaluation,
        CancellationToken cancellationToken) =>
        repository.AddEvaluationAsync(activityId, evaluation, cancellationToken);

    [SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
        Justification = "The draft contains the complete activity update contract.")]
    private static ActivityDraft BuildDraft(
        Activity activity,
        CreateActivityCommand command,
        int acceptedWeight,
        int acceptedDifficulty,
        int xp,
        RecurrenceRule recurrence) =>
        new(
            new ActivityIdentity(activity.OwnerUserId, activity.CreatedByUserId, activity.GroupId),
            new ActivityDetails(
                command.Title,
                command.Description,
                command.Category,
                Weight.Create(acceptedWeight),
                Difficulty.Create(acceptedDifficulty)),
            new ActivitySchedule(command.EstimatedDurationMinutes, xp, recurrence));

    [SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
        Justification = "The evaluation contains the complete immutable evaluation contract.")]
    private static ActivityEvaluation BuildEvaluation(
        CreateActivityCommand command,
        EvaluationResult result,
        RecurrenceRule recurrence,
        DateTimeOffset now)
    {
        var acceptedWeight = Weight.Create(result.RecommendedWeight);
        var acceptedDifficulty = Difficulty.Create(result.RecommendedDifficulty);
        var xp = XpCalculator.Calculate(acceptedWeight, acceptedDifficulty, recurrence);
        return ActivityEvaluation.Create(
            new ActivityEvaluationDraft(
                new ActivityEvaluationValues(
                    command.Weight,
                    command.Difficulty,
                    result.RecommendedWeight,
                    result.RecommendedDifficulty,
                    command.Weight != result.RecommendedWeight || command.Difficulty != result.RecommendedDifficulty),
                new ActivityEvaluationMetadata(
                    result.Justification,
                    result.Confidence,
                    result.Provider,
                    result.ModelId,
                    result.CriteriaVersion),
                new DomainEvaluationResult(
                    ActivityInputHashCalculator.Calculate(new ActivityInputHashData(
                        command.Title,
                        command.Description,
                        command.Category,
                        command.EstimatedDurationMinutes,
                        command.Weight,
                        command.Difficulty,
                        result.CriteriaVersion)),
                    xp)),
            now);
    }

    private static CreateActivityCommand NormalizeRecurrence(
        UpdateActivityCommand command,
        DateOnly tomorrow,
        DateOnly _)
    {
        var startDate = command.Recurrence.StartDate < tomorrow
            ? tomorrow
            : command.Recurrence.StartDate;
        return new CreateActivityCommand(
            command.Title,
            command.Description,
            command.Category,
            command.EstimatedDurationMinutes,
            command.Weight,
            command.Difficulty,
            command.Recurrence with { StartDate = startDate });
    }
}
