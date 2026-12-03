using Questify.Application.Abstractions;
using Questify.Application.Exceptions;
using Questify.Domain.ValueObjects;

namespace Questify.Application.UseCases.Groups;

public sealed class LeaveGroupUseCase(
    GroupAccessService accessService,
    IGroupMemberRepository memberRepository,
    IUnitOfWork unitOfWork)
{
    public async Task ExecuteAsync(
        Guid groupId,
        CancellationToken cancellationToken)
    {
        await unitOfWork.ExecuteInTransactionAsync(
            async token =>
            {
                await memberRepository.LockGroupAsync(groupId, token);
                var member = await accessService.RequireMemberAsync(groupId, token);
                if (member.Role == GroupRole.Leader)
                {
                    throw new ConflictException(
                        "leader_cannot_leave",
                        "O líder não pode sair do grupo.");
                }

                await memberRepository.RemoveAsync(member, token);
            },
            cancellationToken);
    }
}
