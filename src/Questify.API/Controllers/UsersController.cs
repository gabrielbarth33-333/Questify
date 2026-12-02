using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Questify.API.Contracts.Users;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.UseCases.Users;

namespace Questify.API.Controllers;

[ApiController]
[Route("api/v1/users")]
[Authorize]
[SuppressMessage(
    "Major Code Smell",
    "S107:Methods should not have too many parameters",
    Justification = "Controller dependencies are explicit by endpoint.")]
public sealed class UsersController(
    GetCurrentUserProfileUseCase getProfile,
    UpdateCurrentUserProfileUseCase updateProfile,
    GetCurrentUserProgressUseCase getProgress,
    UserHistoryUseCases history) : ControllerBase
{
    [HttpGet("me")]
    [ProducesResponseType(typeof(UserProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserProfileResponse>> GetMe(
        CancellationToken cancellationToken)
    {
        return Ok(await getProfile.ExecuteAsync(cancellationToken));
    }

    [HttpPut("me")]
    [ProducesResponseType(typeof(UserProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserProfileResponse>> UpdateMe(
        [FromBody] UpdateUserProfileRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var command = new UpdateUserProfileCommand(
            request.DisplayName ?? string.Empty,
            request.TimeZoneId ?? string.Empty);

        return Ok(await updateProfile.ExecuteAsync(command, cancellationToken));
    }

    [HttpGet("me/progress")]
    [ProducesResponseType(typeof(UserProgressResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserProgressResponse>> GetProgress(
        CancellationToken cancellationToken)
    {
        return Ok(await getProgress.ExecuteAsync(cancellationToken));
    }

    [HttpGet("me/completions")]
    [ProducesResponseType(typeof(PagedResult<CompletionHistoryItem>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PagedResult<CompletionHistoryItem>>> GetCompletionHistory(
        [FromQuery] CompletionHistoryRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await history.GetCompletionHistoryAsync(
            new CompletionHistoryFilter(
                Guid.Empty,
                new PageRequest(request.Page, request.PageSize),
                ParseDate(request.From, nameof(request.From)),
                ParseDate(request.To, nameof(request.To)),
                request.ActivityId),
            cancellationToken);
        return Ok(result);
    }

    [HttpGet("me/xp-transactions")]
    [ProducesResponseType(typeof(PagedResult<XpTransactionHistoryItem>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PagedResult<XpTransactionHistoryItem>>> GetXpTransactionHistory(
        [FromQuery] XpTransactionHistoryRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await history.GetXpTransactionHistoryAsync(
            new XpTransactionHistoryFilter(
                Guid.Empty,
                new PageRequest(request.Page, request.PageSize),
                ParseDate(request.From, nameof(request.From)),
                ParseDate(request.To, nameof(request.To))),
            cancellationToken);
        return Ok(result);
    }

    [HttpGet("me/agenda")]
    [ProducesResponseType(typeof(IReadOnlyList<AgendaItem>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<AgendaItem>>> GetAgenda(
        [FromQuery] AgendaRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await history.GetAgendaAsync(
            new AgendaQuery(
                ParseDate(request.From, nameof(request.From)),
                ParseDate(request.To, nameof(request.To))),
            cancellationToken);
        return Ok(result);
    }

    private static DateOnly? ParseDate(string? value, string parameterName)
    {
        if (value is null)
        {
            return null;
        }

        if (DateOnly.TryParseExact(
            value,
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var date))
        {
            return date;
        }

        throw new ValidationException(
            "invalid_date",
            $"O parâmetro '{parameterName}' deve estar no formato yyyy-MM-dd.");
    }
}
