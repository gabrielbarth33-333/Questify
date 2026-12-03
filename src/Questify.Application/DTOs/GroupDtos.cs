using Questify.Domain.ValueObjects;

namespace Questify.Application.DTOs;

public sealed record CreateGroupCommand(string Name, string? Description, string TimeZoneId);

public sealed record UpdateGroupCommand(string Name, string? Description, string TimeZoneId);

public sealed record SendGroupInvitationCommand(Guid GroupId, string UsernameOrEmail);

public sealed record GroupResponse(
    Guid Id,
    string Name,
    string? Description,
    string TimeZoneId,
    Guid LeaderUserId,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record GroupMemberResponse(
    Guid UserId,
    string Username,
    string DisplayName,
    GroupRole Role,
    DateTime JoinedAt);

public sealed record GroupInvitationResponse(
    Guid Id,
    Guid GroupId,
    string GroupName,
    Guid InvitedUserId,
    string InvitedUsername,
    InvitationStatus Status,
    DateTime CreatedAt,
    DateTime ExpiresAt,
    DateTime? RespondedAt);

public sealed record AcceptGroupInvitationResponse(InvitationStatus Status);
