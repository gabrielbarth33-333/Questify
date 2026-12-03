namespace Questify.API.Contracts.Groups;

public sealed record CreateGroupRequest(string? Name, string? Description, string? TimeZoneId);

public sealed record UpdateGroupRequest(string? Name, string? Description, string? TimeZoneId);

public sealed record SendInvitationRequest(string? UsernameOrEmail);
