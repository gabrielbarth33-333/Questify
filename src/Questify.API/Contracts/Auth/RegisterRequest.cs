namespace Questify.API.Contracts.Auth;

public sealed record RegisterRequest(
    string Email,
    string Username,
    string DisplayName,
    string Password,
    string? TimeZoneId);
