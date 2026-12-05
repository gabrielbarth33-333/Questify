using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Questify.API.Contracts.Activities;
using Questify.API.Contracts.Groups;
using Questify.API.Extensions;
using Questify.Application.Abstractions;
using Questify.Application.Exceptions;
using Questify.Application.UseCases.Groups;
using AppDtos = Questify.Application.DTOs;
using ContractActivityResponse = Questify.API.Contracts.Activities.ActivityResponse;

namespace Questify.API.Controllers;

[ApiController]
[Route("api/v1/groups/{groupId:guid}/activities")]
[Authorize]
public sealed class GroupActivitiesController(
    GroupActivityManagementUseCases management,
    IGroupActivityCompletionQueries completionQueries,
    ICurrentUser currentUser) : ControllerBase
{
    [HttpPost]
    [EnableRateLimiting(ServiceCollectionExtensions.AiEvaluationRateLimitPolicy)]
    [ProducesResponseType(typeof(ContractActivityResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<ContractActivityResponse>> Create(
        Guid groupId,
        [FromBody] GroupActivityRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await management.CreateAsync(groupId, ToCommand(request), cancellationToken);
        var response = Map(result);
        return CreatedAtAction(nameof(List), new { groupId }, response);
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ContractActivityResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ContractActivityResponse>>> List(
        Guid groupId,
        CancellationToken cancellationToken) =>
        Ok((await management.ListAsync(groupId, cancellationToken)).Select(Map).ToArray());

    [HttpPut("{activityId:guid}")]
    [EnableRateLimiting(ServiceCollectionExtensions.AiEvaluationRateLimitPolicy)]
    [ProducesResponseType(typeof(ContractActivityResponse), StatusCodes.Status200OK)]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters")]
    public async Task<ActionResult<ContractActivityResponse>> Update(
        Guid groupId,
        Guid activityId,
        [FromBody] GroupActivityRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await management.UpdateAsync(
            new AppDtos.GroupActivityUpdateRequest(groupId, activityId, ToUpdateCommand(request)),
            HttpContext.RequestAborted);
        return Ok(Map(result));
    }

    [HttpDelete("{activityId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Archive(
        Guid groupId,
        Guid activityId,
        CancellationToken cancellationToken)
    {
        await management.ArchiveAsync(groupId, activityId, cancellationToken);
        return NoContent();
    }

    [HttpGet("{activityId:guid}/completions")]
    [ProducesResponseType(typeof(IReadOnlyList<GroupCompletionResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<GroupCompletionResponse>>> ListCompletions(
        Guid groupId,
        Guid activityId,
        CancellationToken cancellationToken)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId == Guid.Empty)
        {
            throw new UnauthorizedException("unauthorized", "Autenticação obrigatória.");
        }

        var completions = await completionQueries.ListAsync(
            new AppDtos.GroupActivityCompletionsQuery(groupId, activityId, currentUser.UserId),
            cancellationToken);
        return Ok(completions.Select(completion => new GroupCompletionResponse(
            completion.CompletionId,
            completion.UserId,
            completion.DisplayName,
            completion.OccurrenceDate,
            completion.CompletedAt,
            completion.XpAwarded)).ToArray());
    }

    private static AppDtos.CreateActivityCommand ToCommand(GroupActivityRequest request) =>
        new(request.Title, request.Description, request.Category, request.EstimatedDurationMinutes,
            request.Weight, request.Difficulty,
            request.Recurrence is null ? null! : new AppDtos.ActivityRecurrenceInput(
                request.Recurrence.Type, request.Recurrence.StartDate, request.Recurrence.EndDate,
                request.Recurrence.DaysOfWeek, request.Recurrence.DayOfMonth));

    private static AppDtos.UpdateActivityCommand ToUpdateCommand(GroupActivityRequest request) =>
        new(request.Title, request.Description, request.Category, request.EstimatedDurationMinutes,
            request.Weight, request.Difficulty,
            request.Recurrence is null ? null! : new AppDtos.ActivityRecurrenceInput(
                request.Recurrence.Type, request.Recurrence.StartDate, request.Recurrence.EndDate,
                request.Recurrence.DaysOfWeek, request.Recurrence.DayOfMonth));

    private static ContractActivityResponse Map(AppDtos.ActivityResponse activity) =>
        new(activity.Id, activity.Title, activity.Description, activity.Category, activity.Weight,
            activity.Difficulty, activity.EstimatedDurationMinutes, activity.XpReward,
            new ActivityRecurrenceRequest(activity.Recurrence.Type, activity.Recurrence.StartDate,
                activity.Recurrence.EndDate, activity.Recurrence.DaysOfWeek, activity.Recurrence.DayOfMonth),
            activity.Status, activity.CreatedAt, activity.UpdatedAt,
            activity.Evaluation is null ? null : new ActivityEvaluationResponse(
                activity.Evaluation.RequestedWeight, activity.Evaluation.RequestedDifficulty,
                activity.Evaluation.AcceptedWeight, activity.Evaluation.AcceptedDifficulty,
                activity.Evaluation.WasAdjusted, activity.Evaluation.Justification,
                activity.Evaluation.Confidence, activity.Evaluation.Provider, activity.Evaluation.ModelId,
                activity.Evaluation.CriteriaVersion, activity.Evaluation.InputHash,
                activity.Evaluation.XpRewardCalculated),
            activity.Scope, activity.GroupId);
}
