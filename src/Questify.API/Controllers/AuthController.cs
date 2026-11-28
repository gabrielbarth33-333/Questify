using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Questify.API.Contracts.Auth;
using Questify.API.Extensions;
using Questify.Application.DTOs;
using Questify.Application.UseCases.Users;

namespace Questify.API.Controllers;

[ApiController]
[Route("api/v1/auth")]
[AllowAnonymous]
[EnableRateLimiting(ServiceCollectionExtensions.AuthRateLimitPolicy)]
public sealed class AuthController(RegisterUserUseCase registerUserUseCase) : ControllerBase
{
    [HttpPost("register")]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthResponse>> Register(
        [FromBody] RegisterRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var command = new RegisterCommand(
            request.Email,
            request.Username,
            request.DisplayName,
            request.Password,
            request.TimeZoneId ?? string.Empty);

        var response = await registerUserUseCase.ExecuteAsync(command, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }
}
