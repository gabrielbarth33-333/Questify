using System.Diagnostics.CodeAnalysis;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.Validators;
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
        if (command is null)
        {
            throw new ValidationException("validation_error", "Payload inválido.");
        }

        var usernameOrEmail = GroupRequestValidator.NormalizeUsernameOrEmail(
            command.UsernameOrEmail);
        var now = services.TimeProvider.GetUtcNow();
        await unitOfWork.ExecuteInTransactionAsync(
            async token =>
            {
                await memberRepository.LockGroupAsync(command.GroupId, token);
                var leader = await accessService.RequireLeaderAsync(command.GroupId, token);
                var target = await services.UserRepository.FindByLoginAsync(
                    usernameOrEmail,
                    token);

                if (target is null)
                {
                    throw new NotFoundException("not_found", "Recurso não encontrado");
                }

                if (await memberRepository.FindMemberAsync(command.GroupId, target.Id, token) is not null)
                {
                    throw new ConflictException("already_member", "O usuário já participa do grupo.");
                }

                var existingInvitation =
                    await invitationRepository.FindPendingForGroupAndUserForUpdateAsync(
                        command.GroupId,
                        target.Id,
                        token);
                if (existingInvitation is not null)
                {
                    if (!existingInvitation.IsExpired(now))
                    {
                        throw new ConflictException(
                            "invitation_already_pending",
                            "Já existe um convite pendente para este usuário.");
                    }

                    existingInvitation.Cancel(now);
                }

                if (await memberRepository.CountMembersAsync(command.GroupId, token)
                    >= services.Limits.MaxMembersPerGroup)
                {
                    throw new ConflictException("group_full", "O grupo atingiu o limite de membros.");
                }

                await invitationRepository.AddAsync(
                    GroupInvitation.Create(command.GroupId, target.Id, leader.UserId, now),
                    token);
            },
            cancellationToken);
    }
}
