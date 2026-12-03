using Questify.Application.Abstractions;
using Questify.Application.DTOs;

namespace Questify.Application.UseCases.Groups;

public sealed class ListGroupMembersUseCase(
    GroupAccessService accessService,
    IGroupMemberRepository memberRepository)
{
    public async Task<IReadOnlyList<GroupMemberResponse>> ExecuteAsync(
        Guid groupId,
        CancellationToken cancellationToken)
    {
        await accessService.RequireMemberAsync(groupId, cancellationToken);
        return await memberRepository.ListMembersAsync(groupId, cancellationToken);
    }
}
