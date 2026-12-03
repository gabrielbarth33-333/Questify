using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Questify.API.Contracts.Activities;
using CompletionContracts = Questify.API.Contracts.Activities;
using Questify.API.Extensions;
using ApplicationDtos = Questify.Application.DTOs;
using Questify.Domain.ValueObjects;
using Questify.Application.UseCases.Activities;
using System.Globalization;

namespace Questify.API.Controllers;

[ApiController]
[Route("api/v1/activities")]
[Authorize]
[SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
    Justification = "Controller dependencies are explicit by endpoint.")]
public sealed class ActivitiesController(
    CreateActivityUseCase createActivity,
    ActivityManagementUseCases management,
    CompleteOccurrenceUseCase completeOccurrence,
    GetActivityOccurrencesUseCase getOccurrences) : ControllerBase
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

    [HttpPost("{id:guid}/completions")]
    [ProducesResponseType(typeof(CompletionContracts.CompletionResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<CompletionContracts.CompletionResponse>> Complete(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await completeOccurrence.ExecuteAsync(
            new ApplicationDtos.CompleteOccurrenceCommand(id),
            cancellationToken);
        var response = new CompletionContracts.CompletionResponse(
            result.CompletionId,
            result.ActivityId,
            result.OccurrenceDate,
            result.CompletedAt,
            result.XpAwarded,
            result.XpCappedByDailyLimit,
            result.TotalXp,
            result.Level,
            result.LeveledUp,
            result.CurrentStreak);
        return CreatedAtAction(nameof(Get), new { id }, response);
    }

    [HttpGet("{id:guid}/occurrences")]
    [ProducesResponseType(typeof(IReadOnlyList<OccurrenceResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<OccurrenceResponse>>> Occurrences(
        Guid id,
        [FromQuery] OccurrenceRangeRequest range,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(range);
        var fromDate = ParseDate(range.From, nameof(range.From));
        var toDate = ParseDate(range.To, nameof(range.To));
        if (fromDate > toDate)
        {
            throw new Questify.Domain.Exceptions.DomainException(
                "invalid_occurrence_interval",
                "A data inicial não pode ser posterior à data final.");
        }

        if (toDate.DayNumber - fromDate.DayNumber > 31)
        {
            throw new Questify.Domain.Exceptions.DomainException(
                "invalid_occurrence_interval",
                "O intervalo de ocorrências não pode exceder 31 dias.");
        }

        var result = await getOccurrences.ExecuteAsync(
            new ApplicationDtos.GetOccurrencesQuery(id, fromDate, toDate),
            cancellationToken);
        return Ok(result.Select(item => new OccurrenceResponse(item.Date, item.IsCompleted)).ToArray());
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

    private static DateOnly ParseDate(string? value, string parameterName)
    {
        if (DateOnly.TryParseExact(
                value,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var date))
        {
            return date;
        }

        throw new Questify.Application.Exceptions.ValidationException(
            "invalid_date",
            $"O parâmetro '{parameterName}' deve estar no formato yyyy-MM-dd.");
    }
}
