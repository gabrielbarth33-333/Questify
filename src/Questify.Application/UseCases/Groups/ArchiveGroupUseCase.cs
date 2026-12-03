using System.Diagnostics.CodeAnalysis;
using Questify.Application.Abstractions;

namespace Questify.Application.UseCases.Groups;

[SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
    Justification = "Use case dependencies are explicit by design.")]
public sealed class ArchiveGroupUseCase(
    GroupAccessService accessService,
    IGroupRepository groupRepository,
    IGroupMemberRepository memberRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task ExecuteAsync(Guid groupId, CancellationToken cancellationToken)
    {
        await unitOfWork.ExecuteInTransactionAsync(
            async token =>
            {
                await memberRepository.LockGroupAsync(groupId, token);
                await accessService.RequireLeaderAsync(groupId, token);
                var group = await accessService.RequireVisibleGroupAsync(groupId, token);
                group.Archive(timeProvider.GetUtcNow());
                await groupRepository.UpdateAsync(group, token);
            },
            cancellationToken);
    }
}
