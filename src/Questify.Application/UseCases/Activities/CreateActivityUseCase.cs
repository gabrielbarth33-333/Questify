using System.Diagnostics.CodeAnalysis;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.Validators;
using Questify.Domain.Entities;
using Questify.Domain.Services;
using Questify.Domain.ValueObjects;
using EvaluationResult = Questify.Application.DTOs.ActivityEvaluationResult;

namespace Questify.Application.UseCases.Activities;

public sealed class CreateActivityUseCase
{
    private const int MaximumActiveActivities = 100;
    private readonly ICurrentUser _currentUser;
    private readonly IActivityRepository _repository;
    private readonly IActivityEvaluator _evaluator;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IActivityEvaluationResultValidator _evaluationValidator;

    [SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
        Justification = "Use case dependencies are explicit by design.")]
    public CreateActivityUseCase(
        ICurrentUser currentUser,
        IActivityRepository repository,
        IActivityEvaluator evaluator,
        IUnitOfWork unitOfWork,
        IActivityEvaluationResultValidator evaluationValidator)
    {
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _evaluator = evaluator ?? throw new ArgumentNullException(nameof(evaluator));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _evaluationValidator = evaluationValidator ?? throw new ArgumentNullException(nameof(evaluationValidator));
    }

    public async Task<ActivityResponse> ExecuteAsync(
        CreateActivityCommand command,
        CancellationToken cancellationToken)
    {
        EnsureAuthenticated();
        var now = TimeProvider.System.GetUtcNow();
        var normalized = new ActivityRequestValidator(DateOnly.FromDateTime(now.UtcDateTime))
            .ValidateAndNormalize(command);
        await EnsureActiveLimitAsync(cancellationToken);

        var evaluationRequest = new ActivityEvaluationRequest(
            normalized.Title,
            normalized.Description,
            normalized.Category,
            normalized.EstimatedDurationMinutes,
            normalized.Weight,
            normalized.Difficulty);
        var result = await EvaluateAsync(evaluationRequest, cancellationToken);
        var (activity, evaluation) = BuildEntities(normalized, result, now);

        await _unitOfWork.ExecuteInTransactionAsync(
            token => _repository.AddAsync(activity, evaluation, token),
            cancellationToken);
        return Map(activity, evaluation);
    }

    private async Task<EvaluationResult> EvaluateAsync(
        ActivityEvaluationRequest request,
        CancellationToken cancellationToken)
    {
        var evaluated = await _evaluator.EvaluateAsync(request, cancellationToken);
        return _evaluationValidator.ValidateAndNormalize(evaluated);
    }

    private (Activity Activity, ActivityEvaluation Evaluation) BuildEntities(
        CreateActivityCommand command,
        EvaluationResult result,
        DateTimeOffset now)
    {
        var recurrence = command.Recurrence.ToRule(DateOnly.FromDateTime(now.UtcDateTime));
        var acceptedWeight = Weight.Create(result.RecommendedWeight);
        var acceptedDifficulty = Difficulty.Create(result.RecommendedDifficulty);
        var xp = XpCalculator.Calculate(acceptedWeight, acceptedDifficulty, recurrence);
        var activity = Activity.Create(
            new ActivityDraft(
                new ActivityIdentity(_currentUser.UserId, _currentUser.UserId),
                new ActivityDetails(command.Title, command.Description, command.Category,
                    acceptedWeight, acceptedDifficulty),
                new ActivitySchedule(command.EstimatedDurationMinutes, xp, recurrence)),
            now);
        var evaluation = ActivityEvaluation.Create(
            new ActivityEvaluationDraft(
                CreateEvaluationValues(command, result),
                new ActivityEvaluationMetadata(result.Justification, result.Confidence, result.Provider,
                    result.ModelId, result.CriteriaVersion),
                new Domain.Entities.ActivityEvaluationResult(CreateHash(command, result), xp)),
            now);
        return (activity, evaluation);
    }

    private static ActivityEvaluationValues CreateEvaluationValues(
        CreateActivityCommand command,
        EvaluationResult result) =>
        new(
            command.Weight,
            command.Difficulty,
            result.RecommendedWeight,
            result.RecommendedDifficulty,
            command.Weight != result.RecommendedWeight || command.Difficulty != result.RecommendedDifficulty);

    private static string CreateHash(
        CreateActivityCommand command,
        EvaluationResult result) =>
        ActivityInputHashCalculator.Calculate(new ActivityInputHashData(
            command.Title,
            command.Description,
            command.Category,
            command.EstimatedDurationMinutes,
            command.Weight,
            command.Difficulty,
            result.CriteriaVersion));

    private async Task EnsureActiveLimitAsync(CancellationToken cancellationToken)
    {
        if (await _repository.CountActiveByOwnerAsync(_currentUser.UserId, cancellationToken) >= MaximumActiveActivities)
        {
            throw new ConflictException("activity_limit_reached", "Limite de atividades ativas atingido.");
        }
    }

    private void EnsureAuthenticated()
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId == Guid.Empty)
        {
            throw new UnauthorizedException("unauthorized", "Autenticação obrigatória.");
        }
    }

    private static ActivityResponse Map(Activity activity, ActivityEvaluation evaluation) =>
        new(
            activity.Id,
            activity.Title,
            activity.Description,
            activity.Category,
            activity.Weight.Value,
            activity.Difficulty.Value,
            activity.EstimatedDurationMinutes,
            activity.XpReward,
            MapRecurrence(activity),
            activity.Status,
            activity.CreatedAt,
            activity.UpdatedAt,
            MapEvaluation(evaluation));

    private static ActivityRecurrenceInput MapRecurrence(Activity activity) =>
        new(
            activity.RecurrenceRule.Type,
            activity.RecurrenceRule.StartDate,
            activity.RecurrenceRule.EndDate,
            activity.RecurrenceRule.DaysOfWeek,
            activity.RecurrenceRule.DayOfMonth);

    private static ActivityEvaluationResponse MapEvaluation(ActivityEvaluation evaluation) =>
        new(
            evaluation.RequestedWeight,
            evaluation.RequestedDifficulty,
            evaluation.AcceptedWeight,
            evaluation.AcceptedDifficulty,
            evaluation.WasAdjusted,
            evaluation.Justification,
            evaluation.Confidence,
            evaluation.Provider,
            evaluation.ModelId,
            evaluation.CriteriaVersion,
            evaluation.InputHash,
            evaluation.XpRewardCalculated);
}
