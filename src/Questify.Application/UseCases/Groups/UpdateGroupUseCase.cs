using System.Diagnostics.CodeAnalysis;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;

namespace Questify.Application.UseCases.Groups;

[SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
    Justification = "Use case dependencies are explicit by design.")]
public sealed class UpdateGroupUseCase(
    GroupAccessService accessService,
    IGroupRepository groupRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<GroupResponse> ExecuteAsync(
        Guid groupId,
        UpdateGroupCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await accessService.RequireLeaderAsync(groupId, cancellationToken);
        var group = await accessService.RequireVisibleGroupAsync(groupId, cancellationToken);
        var leader = await accessService.RequireLeaderAsync(groupId, cancellationToken);
        var now = timeProvider.GetUtcNow();

        group.Update(command.Name, command.Description, command.TimeZoneId, now);
        await unitOfWork.ExecuteInTransactionAsync(
            token => groupRepository.UpdateAsync(group, token),
            cancellationToken);

        return new GroupResponse(
            group.Id,
            group.Name,
            group.Description,
            group.TimeZoneId,
            leader.UserId,
            group.CreatedAt,
            group.UpdatedAt);
    }
}
