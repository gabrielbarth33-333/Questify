using System.Diagnostics.CodeAnalysis;
using Questify.Domain.Exceptions;
using Questify.Domain.ValueObjects;

namespace Questify.Domain.Entities;

public sealed class GroupInvitation
{
    private GroupInvitation()
    {
        Status = InvitationStatus.Pending;
        CreatedAt = DateTime.UnixEpoch;
        ExpiresAt = DateTime.UnixEpoch;
    }

    public Guid Id { get; private set; }

    public Guid GroupId { get; private set; }

    public Guid InvitedUserId { get; private set; }

    public Guid InvitedByUserId { get; private set; }

    public InvitationStatus Status { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime ExpiresAt { get; private set; }

    public DateTime? RespondedAt { get; private set; }

    public bool IsPending => Status == InvitationStatus.Pending;

    [SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters", Justification = "Factory signature is defined by the phase-6 domain contract.")]
    public static GroupInvitation Create(
        Guid groupId,
        Guid invitedUserId,
        Guid invitedByUserId,
        DateTimeOffset now)
    {
        ValidateIds(groupId, invitedUserId, invitedByUserId);
        var createdAt = now.UtcDateTime;

        return new GroupInvitation
        {
            Id = Guid.NewGuid(),
            GroupId = groupId,
            InvitedUserId = invitedUserId,
            InvitedByUserId = invitedByUserId,
            Status = InvitationStatus.Pending,
            CreatedAt = createdAt,
            ExpiresAt = createdAt.AddDays(7)
        };
    }

    public bool IsExpired(DateTimeOffset now) =>
        now.UtcDateTime >= ExpiresAt;

    public void Accept(DateTimeOffset now)
    {
        EnsurePending();
        EnsureNotExpired(now);
        TransitionTo(InvitationStatus.Accepted, now);
    }

    public void Decline(DateTimeOffset now)
    {
        EnsurePending();
        EnsureNotExpired(now);
        TransitionTo(InvitationStatus.Declined, now);
    }

    public void Cancel(DateTimeOffset now)
    {
        TransitionTo(InvitationStatus.Cancelled, now);
    }

    private void TransitionTo(InvitationStatus status, DateTimeOffset now)
    {
        EnsurePending();

        Status = status;
        RespondedAt = now.UtcDateTime;
    }

    private void EnsurePending()
    {
        if (Status != InvitationStatus.Pending)
        {
            throw new DomainException(
                "invitation_not_pending",
                "O convite não está pendente.");
        }
    }

    private void EnsureNotExpired(DateTimeOffset now)
    {
        if (IsExpired(now))
        {
            throw new DomainException(
                "invitation_expired",
                "O convite expirou.");
        }
    }

    private static void ValidateIds(Guid groupId, Guid invitedUserId, Guid invitedByUserId)
    {
        if (groupId == Guid.Empty)
        {
            throw new ArgumentException("O grupo é obrigatório.", nameof(groupId));
        }

        if (invitedUserId == Guid.Empty)
        {
            throw new ArgumentException("O usuário convidado é obrigatório.", nameof(invitedUserId));
        }

        if (invitedByUserId == Guid.Empty)
        {
            throw new ArgumentException("O autor do convite é obrigatório.", nameof(invitedByUserId));
        }
    }
}
