namespace Questify.Domain.Events;

public sealed record GroupMemberJoined(
    Guid GroupId,
    Guid UserId,
    DateTime JoinedAt);
