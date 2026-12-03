using Questify.Application.Abstractions;
using Questify.Application.Exceptions;
using Questify.Domain.ValueObjects;

namespace Questify.Application.UseCases.Groups;

public sealed class RemoveGroupMemberUseCase(
    GroupAccessService accessService,
    IGroupMemberRepository memberRepository,
    IUnitOfWork unitOfWork)
{
    public async Task ExecuteAsync(
        Guid groupId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        await unitOfWork.ExecuteInTransactionAsync(
            async token =>
            {
                await memberRepository.LockGroupAsync(groupId, token);
                await accessService.RequireLeaderAsync(groupId, token);

                var member = await memberRepository.FindMemberAsync(groupId, userId, token);
                if (member is null)
                {
                    throw new NotFoundException("not_found", "Recurso não encontrado");
                }

                if (member.Role == GroupRole.Leader)
                {
                    throw new ConflictException(
                        "cannot_remove_leader",
                        "O líder não pode ser removido.");
                }

                await memberRepository.RemoveAsync(member, token);
            },
            cancellationToken);
    }
}
