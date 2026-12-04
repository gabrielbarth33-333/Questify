using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Domain.Entities;

namespace Questify.Application.UseCases.Activities;

internal static class ActivityUseCaseSupport
{
    public static void EnsureAuthenticated(ICurrentUser currentUser)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId == Guid.Empty)
        {
            throw new UnauthorizedException("unauthorized", "Autenticação obrigatória.");
        }
    }

    public static void EnsureCanBeCompleted(Activity activity)
    {
        if (activity.Status == Domain.ValueObjects.ActivityStatus.Archived)
        {
            throw new ConflictException(
                "activity_archived",
                "Atividades arquivadas não podem ser concluídas.");
        }
    }

    public static ActivityResponse Map(Activity activity, ActivityEvaluationResponse? evaluation = null) =>
        new ActivityResponse(
            activity.Id,
            activity.Title,
            activity.Description,
            activity.Category,
            activity.Weight.Value,
            activity.Difficulty.Value,
            activity.EstimatedDurationMinutes,
            activity.XpReward,
            new ActivityRecurrenceInput(
                activity.RecurrenceRule.Type,
                activity.RecurrenceRule.StartDate,
                activity.RecurrenceRule.EndDate,
                activity.RecurrenceRule.DaysOfWeek,
                activity.RecurrenceRule.DayOfMonth),
            activity.Status,
            activity.CreatedAt,
            activity.UpdatedAt,
            evaluation)
        {
            Scope = activity.GroupId.HasValue ? "Group" : "Personal",
            GroupId = activity.GroupId
        };

    public static ActivityEvaluationResponse Map(ActivityEvaluation evaluation) =>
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
