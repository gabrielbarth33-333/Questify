namespace Questify.API.Contracts.Users;

public sealed record UpdateUserProfileRequest(
    string? DisplayName,
    string? TimeZoneId);
