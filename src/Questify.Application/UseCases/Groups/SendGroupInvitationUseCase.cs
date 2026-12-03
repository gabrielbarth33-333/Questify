using System.Diagnostics.CodeAnalysis;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Domain.Entities;

namespace Questify.Application.UseCases.Groups;

[SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
    Justification = "Use case dependencies are explicit by design.")]
[SuppressMessage("Major Code Smell", "S138:Methods should not be too long",
    Justification = "The invitation workflow keeps its domain validations in one transaction boundary.")]
public sealed class SendGroupInvitationUseCase(
    GroupAccessService accessService,
    IGroupInvitationRepository invitationRepository,
    IGroupMemberRepository memberRepository,
    IUnitOfWork unitOfWork,
    GroupInvitationServices services)
{
    public async Task ExecuteAsync(
        SendGroupInvitationCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var leader = await accessService.RequireLeaderAsync(command.GroupId, cancellationToken);
        var target = await services.UserRepository.FindByLoginAsync(
            command.UsernameOrEmail.Trim(),
            cancellationToken);

        if (target is null)
        {
            throw new NotFoundException("not_found", "Recurso não encontrado");
        }

        if (await memberRepository.FindMemberAsync(command.GroupId, target.Id, cancellationToken) is not null)
        {
            throw new ConflictException("already_member", "O usuário já participa do grupo.");
        }

        if (await invitationRepository.ExistsPendingAsync(command.GroupId, target.Id, cancellationToken))
        {
            throw new ConflictException(
                "invitation_already_pending",
                "Já existe um convite pendente para este usuário.");
        }

        if (await memberRepository.CountMembersAsync(command.GroupId, cancellationToken)
            >= services.Limits.MaxMembersPerGroup)
        {
            throw new ConflictException("group_full", "O grupo atingiu o limite de membros.");
        }

        var invitation = GroupInvitation.Create(
            command.GroupId,
            target.Id,
            leader.UserId,
            services.TimeProvider.GetUtcNow());

        await unitOfWork.ExecuteInTransactionAsync(
            token => invitationRepository.AddAsync(invitation, token),
            cancellationToken);
    }
}
