namespace Questify.Application.DTOs;

public sealed record RegisterCommand(
    string Email,
    string Username,
    string DisplayName,
    string Password,
    string TimeZoneId);

public sealed record LoginCommand(
    string EmailOrUsername,
    string Password);

public sealed record TokenResult(
    string AccessToken,
    DateTimeOffset ExpiresAt);

public sealed record UserAuthDto(
    Guid Id,
    string Email,
    string Username,
    string DisplayName);

public sealed record AuthResponse(
    TokenResult Token,
    UserAuthDto User);
