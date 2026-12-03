using System.Diagnostics.CodeAnalysis;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.Options;
using Questify.Domain.Entities;
using Questify.Domain.Events;
using Questify.Domain.Exceptions;

namespace Questify.Application.UseCases.Groups;

[SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
    Justification = "The acceptance workflow dependencies are explicit by design.")]
[SuppressMessage("Major Code Smell", "S138:Methods should not be too long",
    Justification = "The transaction boundary keeps invitation acceptance atomic.")]
public sealed class AcceptGroupInvitationUseCase(
    ICurrentUser currentUser,
    IGroupInvitationRepository invitationRepository,
    IGroupMemberRepository memberRepository,
    IUnitOfWork unitOfWork,
    GroupAcceptanceServices services)
{
    public async Task<AcceptGroupInvitationResponse> ExecuteAsync(
        Guid invitationId,
        CancellationToken cancellationToken)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId == Guid.Empty)
        {
            throw new UnauthorizedException("unauthorized", "Autenticação obrigatória.");
        }

        var userId = currentUser.UserId;
        var now = services.TimeProvider.GetUtcNow();
        GroupInvitation? acceptedInvitation = null;

        await unitOfWork.ExecuteInTransactionAsync(
            async token =>
            {
                var groupId = await invitationRepository.FindGroupIdAsync(
                    invitationId,
                    token);
                if (groupId is null)
                {
                    throw new NotFoundException("not_found", "Recurso não encontrado.");
                }

                await memberRepository.LockGroupAsync(groupId.Value, token);

                if (await services.GroupRepository.FindActiveByIdAsync(groupId.Value, token) is null)
                {
                    throw new NotFoundException("not_found", "Recurso não encontrado.");
                }

                var invitation = await invitationRepository.FindForUpdateAsync(
                    invitationId,
                    userId,
                    token);

                if (invitation is null)
                {
                    throw new NotFoundException("not_found", "Recurso não encontrado.");
                }

                if (invitation.GroupId != groupId.Value)
                {
                    throw new ConflictException(
                        "concurrency_conflict",
                        "O convite foi alterado por outra operação.");
                }

                EnsureInvitationCanBeAccepted(invitation, now);

                if (await memberRepository.FindMemberAsync(invitation.GroupId, userId, token)
                    is not null)
                {
                    throw new ConflictException(
                        "already_member",
                        "O usuário já participa do grupo.");
                }

                await EnsureUserGroupLimitAsync(userId, token);
                await EnsureGroupMemberLimitAsync(invitation.GroupId, token);

                var member = GroupMember.CreateMember(invitation.GroupId, userId, now);
                await memberRepository.AddAsync(member, token);

                try
                {
                    invitation.Accept(now);
                }
                catch (DomainException exception)
                {
                    throw new ConflictException(exception.Code, exception.Message);
                }

                await invitationRepository.UpdateAsync(invitation, token);
                acceptedInvitation = invitation;
            },
            cancellationToken);

        await services.EventDispatcher.PublishAsync(
            new GroupMemberJoined(acceptedInvitation!.GroupId, userId, now.UtcDateTime),
            cancellationToken);

        return new AcceptGroupInvitationResponse(acceptedInvitation.Status);
    }

    private async Task EnsureUserGroupLimitAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        if (await services.GroupRepository.CountActiveMembershipsAsync(userId, cancellationToken)
            >= services.Limits.MaxGroupsPerUser)
        {
            throw new ConflictException(
                "group_limit_reached",
                "Limite de grupos atingido.");
        }
    }

    private async Task EnsureGroupMemberLimitAsync(
        Guid groupId,
        CancellationToken cancellationToken)
    {
        if (await memberRepository.CountMembersAsync(groupId, cancellationToken)
            >= services.Limits.MaxMembersPerGroup)
        {
            throw new ConflictException(
                "group_full",
                "O grupo atingiu o limite de membros.");
        }
    }

    private static void EnsureInvitationCanBeAccepted(
        GroupInvitation invitation,
        DateTimeOffset now)
    {
        if (!invitation.IsPending)
        {
            throw new ConflictException(
                "invitation_not_pending",
                "O convite não está pendente.");
        }

        if (invitation.IsExpired(now))
        {
            throw new ConflictException("invitation_expired", "O convite expirou.");
        }
    }
}
