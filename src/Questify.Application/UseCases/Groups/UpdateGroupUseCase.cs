using System.Diagnostics.CodeAnalysis;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.Validators;

namespace Questify.Application.UseCases.Groups;

[SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
    Justification = "Use case dependencies are explicit by design.")]
public sealed class UpdateGroupUseCase(
    GroupAccessService accessService,
    IGroupRepository groupRepository,
    IGroupMemberRepository memberRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<GroupResponse> ExecuteAsync(
        Guid groupId,
        UpdateGroupCommand command,
        CancellationToken cancellationToken)
    {
        if (command is null)
        {
            throw new ValidationException("validation_error", "Payload inválido.");
        }

        ValidateCommand(command);
        GroupResponse? response = null;
        await unitOfWork.ExecuteInTransactionAsync(
            async token =>
            {
                await memberRepository.LockGroupAsync(groupId, token);
                var leader = await accessService.RequireLeaderAsync(groupId, token);
                var group = await accessService.RequireVisibleGroupAsync(groupId, token);
                group.Update(
                    command.Name,
                    command.Description,
                    command.TimeZoneId,
                    timeProvider.GetUtcNow());
                await groupRepository.UpdateAsync(group, token);
                response = new GroupResponse(
                    group.Id,
                    group.Name,
                    group.Description,
                    group.TimeZoneId,
                    leader.UserId,
                    group.CreatedAt,
                    group.UpdatedAt);
            },
            cancellationToken);

        return response!;
    }

    private static void ValidateCommand(UpdateGroupCommand command) =>
        GroupRequestValidator.ValidateGroup(
            command.Name,
            command.Description,
            command.TimeZoneId);
}
