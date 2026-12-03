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
        await accessService.RequireLeaderAsync(groupId, cancellationToken);

        var member = await memberRepository.FindMemberAsync(
            groupId,
            userId,
            cancellationToken);

        if (member is null || member.RemovedAt.HasValue)
        {
            throw new NotFoundException("not_found", "Recurso não encontrado");
        }

        if (member.Role == GroupRole.Leader)
        {
            throw new ConflictException(
                "cannot_remove_leader",
                "O líder não pode ser removido.");
        }

        await unitOfWork.ExecuteInTransactionAsync(
            token =>
            {
                member.Remove(DateTimeOffset.UtcNow);
                return memberRepository.RemoveAsync(member, token);
            },
            cancellationToken);
    }
}
