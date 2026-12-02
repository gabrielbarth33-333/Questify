using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Questify.API.Contracts.Activities;
using Questify.API.Extensions;
using Questify.Domain.ValueObjects;
using Questify.Application.UseCases.Activities;

namespace Questify.API.Controllers;

[ApiController]
[Route("api/v1/activities")]
[Authorize]
[SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
    Justification = "Controller dependencies are explicit by endpoint.")]
public sealed class ActivitiesController(
    CreateActivityUseCase createActivity,
    ActivityManagementUseCases management) : ControllerBase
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

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ActivityResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<ActivityResponse>>> List(
        [FromQuery] ActivityStatus? status,
        [FromQuery] ActivityCategory? category,
        CancellationToken cancellationToken)
    {
        var result = await management.ListAsync(status, category, cancellationToken);
        return Ok(result.Select(Map).ToArray());
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ActivityResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ActivityResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        Map(await management.GetAsync(id, cancellationToken));

    [HttpPut("{id:guid}")]
    [EnableRateLimiting(ServiceCollectionExtensions.AiEvaluationRateLimitPolicy)]
    [ProducesResponseType(typeof(ActivityResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ActivityResponse>> Update(
        Guid id,
        [FromBody] ActivityRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await management.UpdateAsync(
            id,
            ToUpdateCommand(request),
            cancellationToken);
        return Ok(Map(result));
    }

    [HttpPost("{id:guid}/archive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Archive(Guid id, CancellationToken cancellationToken)
    {
        await management.ArchiveAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}/evaluations")]
    [ProducesResponseType(typeof(IReadOnlyList<ActivityEvaluationResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<ActivityEvaluationResponse>>> Evaluations(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await management.EvaluationsAsync(id, cancellationToken);
        return Ok(result.Select(Map).ToArray());
    }

    private static Questify.Application.DTOs.UpdateActivityCommand ToUpdateCommand(ActivityRequest request) =>
        new(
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
                    request.Recurrence.DayOfMonth));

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

    private static ActivityEvaluationResponse Map(Application.DTOs.ActivityEvaluationResponse evaluation) =>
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
