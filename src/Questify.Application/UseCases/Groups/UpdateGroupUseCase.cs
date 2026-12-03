using System.Diagnostics.CodeAnalysis;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;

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
        ArgumentNullException.ThrowIfNull(command);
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
}
