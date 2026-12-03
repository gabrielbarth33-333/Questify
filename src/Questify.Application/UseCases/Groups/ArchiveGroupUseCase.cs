using System.Diagnostics.CodeAnalysis;
using Questify.Application.Abstractions;

namespace Questify.Application.UseCases.Groups;

[SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
    Justification = "Use case dependencies are explicit by design.")]
public sealed class ArchiveGroupUseCase(
    GroupAccessService accessService,
    IGroupRepository groupRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task ExecuteAsync(Guid groupId, CancellationToken cancellationToken)
    {
        await accessService.RequireLeaderAsync(groupId, cancellationToken);
        var group = await accessService.RequireVisibleGroupAsync(groupId, cancellationToken);
        group.Archive(timeProvider.GetUtcNow());
        await unitOfWork.ExecuteInTransactionAsync(
            token => groupRepository.UpdateAsync(group, token),
            cancellationToken);
    }
}
