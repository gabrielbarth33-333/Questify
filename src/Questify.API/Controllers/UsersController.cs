using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Questify.API.Contracts.Users;
using Questify.Application.DTOs;
using Questify.Application.UseCases.Users;

namespace Questify.API.Controllers;

[ApiController]
[Route("api/v1/users")]
[Authorize]
public sealed class UsersController(
    GetCurrentUserProfileUseCase getProfile,
    UpdateCurrentUserProfileUseCase updateProfile,
    GetCurrentUserProgressUseCase getProgress) : ControllerBase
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
}
