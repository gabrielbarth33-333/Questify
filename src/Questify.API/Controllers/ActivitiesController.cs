using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Questify.API.Contracts.Activities;
using Questify.API.Extensions;
using Questify.Application.UseCases.Activities;

namespace Questify.API.Controllers;

[ApiController]
[Route("api/v1/activities")]
[Authorize]
public sealed class ActivitiesController(CreateActivityUseCase createActivity) : ControllerBase
{
    [HttpPost]
    [EnableRateLimiting(ServiceCollectionExtensions.AiEvaluationRateLimitPolicy)]
    [ProducesResponseType(typeof(ActivityResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ActivityResponse>> Create(
        [FromBody] ActivityRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var result = await createActivity.ExecuteAsync(
            new Questify.Application.DTOs.CreateActivityCommand(
                request.Title,
                request.Description,
                request.Category,
                request.EstimatedDurationMinutes,
                request.Weight,
                request.Difficulty,
                request.Recurrence is null
                    ? null!
                    : new Questify.Application.DTOs.ActivityRecurrenceInput(
                        request.Recurrence.Type,
                        request.Recurrence.StartDate,
                        request.Recurrence.EndDate,
                        request.Recurrence.DaysOfWeek,
                        request.Recurrence.DayOfMonth)),
            cancellationToken);

        var response = Map(result);
        return CreatedAtAction(nameof(Get), new { id = response.Id }, response);
    }

    [HttpGet("{id:guid}")]
    public IActionResult Get(Guid id) => NotFound();

    private static ActivityResponse Map(Application.DTOs.ActivityResponse activity) =>
        new(
            activity.Id,
            activity.Title,
            activity.Description,
            activity.Category,
            activity.Weight,
            activity.Difficulty,
            activity.EstimatedDurationMinutes,
            activity.XpReward,
            new ActivityRecurrenceRequest(
                activity.Recurrence.Type,
                activity.Recurrence.StartDate,
                activity.Recurrence.EndDate,
                activity.Recurrence.DaysOfWeek,
                activity.Recurrence.DayOfMonth),
            activity.Status,
            activity.CreatedAt,
            activity.UpdatedAt,
            MapEvaluation(activity.Evaluation));

    private static ActivityEvaluationResponse? MapEvaluation(
        Application.DTOs.ActivityEvaluationResponse? evaluation) =>
        evaluation is null
            ? null
            : new ActivityEvaluationResponse(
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
