using System.Diagnostics.CodeAnalysis;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.Validators;
using Questify.Domain.Entities;
using Questify.Domain.Events;

namespace Questify.Application.UseCases.Groups;

[SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
    Justification = "Use case dependencies are explicit by design.")]
[SuppressMessage("Major Code Smell", "S138:Methods should not be too long",
    Justification = "The group creation workflow keeps validation and persistence in one application operation.")]
public sealed class CreateGroupUseCase(
    ICurrentUser currentUser,
    IGroupRepository groupRepository,
    IGroupMemberRepository memberRepository,
    IUnitOfWork unitOfWork,
    GroupCreationServices services)
{
    public async Task<GroupResponse> ExecuteAsync(
        CreateGroupCommand command,
        CancellationToken cancellationToken)
    {
        if (command is null)
        {
            throw new ValidationException("validation_error", "Payload inválido.");
        }

        ValidateCommand(command);
        var userId = RequireAuthenticatedUser();
        if (await services.UserRepository.FindByIdAsync(userId, cancellationToken) is null)
        {
            throw new NotFoundException("user_not_found", "Usuário não encontrado.");
        }

        var now = services.Settings.TimeProvider.GetUtcNow();
        var group = Group.Create(command.Name, command.Description, command.TimeZoneId, now);
        var leader = GroupMember.CreateLeader(group.Id, userId, now);

        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            if (await groupRepository.CountActiveMembershipsAsync(userId, token)
                >= services.Settings.Limits.MaxGroupsPerUser)
            {
                throw new ConflictException("group_limit_reached", "Limite de grupos atingido.");
            }

            await groupRepository.AddAsync(group, token);
            await memberRepository.AddAsync(leader, token);
        }, cancellationToken);

        await services.EventDispatcher.PublishAsync(
            new GroupMemberJoined(group.Id, userId, leader.JoinedAt),
            cancellationToken);

        return new GroupResponse(
            group.Id,
            group.Name,
            group.Description,
            group.TimeZoneId,
            userId,
            group.CreatedAt,
            group.UpdatedAt);
    }

    private Guid RequireAuthenticatedUser() =>
        !currentUser.IsAuthenticated || currentUser.UserId == Guid.Empty
            ? throw new UnauthorizedException("unauthorized", "Autenticação obrigatória.")
            : currentUser.UserId;

    private static void ValidateCommand(CreateGroupCommand command) =>
        GroupRequestValidator.ValidateGroup(
            command.Name,
            command.Description,
            command.TimeZoneId);
}
