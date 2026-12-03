using System.Diagnostics.CodeAnalysis;
using Questify.Domain.Exceptions;
using Questify.Domain.ValueObjects;

namespace Questify.Domain.Entities;

public sealed class GroupMember
{
    private GroupMember()
    {
        Role = GroupRole.Member;
        JoinedAt = DateTime.UnixEpoch;
    }

    public Guid GroupId { get; private set; }

    public Guid UserId { get; private set; }

    public GroupRole Role { get; private set; }

    public DateTime JoinedAt { get; private set; }

    public DateTime? RemovedAt { get; private set; }

    public static GroupMember CreateLeader(Guid groupId, Guid userId, DateTimeOffset now) =>
        Create(groupId, userId, GroupRole.Leader, now);

    public static GroupMember CreateMember(Guid groupId, Guid userId, DateTimeOffset now) =>
        Create(groupId, userId, GroupRole.Member, now);

    public void Remove(DateTimeOffset now)
    {
        if (Role == GroupRole.Leader)
        {
            throw new DomainException("leader_cannot_leave", "O líder não pode sair ou ser removido.");
        }

        RemovedAt ??= now.UtcDateTime;
    }

    [SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters", Justification = "Factory helper preserves the public phase-6 factory signatures.")]
    private static GroupMember Create(
        Guid groupId,
        Guid userId,
        GroupRole role,
        DateTimeOffset now)
    {
        if (groupId == Guid.Empty)
        {
            throw new ArgumentException("O grupo é obrigatório.", nameof(groupId));
        }

        if (userId == Guid.Empty)
        {
            throw new ArgumentException("O usuário é obrigatório.", nameof(userId));
        }

        return new GroupMember
        {
            GroupId = groupId,
            UserId = userId,
            Role = role,
            JoinedAt = now.UtcDateTime
        };
    }
}
