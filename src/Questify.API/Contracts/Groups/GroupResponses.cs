using Questify.Domain.ValueObjects;

namespace Questify.API.Contracts.Groups;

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
