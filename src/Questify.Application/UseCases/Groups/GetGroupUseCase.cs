using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;

namespace Questify.Application.UseCases.Groups;

public sealed class GetGroupUseCase(
    GroupAccessService accessService,
    IGroupRepository groupRepository)
{
    public async Task<GroupResponse> ExecuteAsync(
        Guid groupId,
        CancellationToken cancellationToken)
    {
        var userId = accessService.RequireAuthenticatedUser();
        var group = (await groupRepository.ListVisibleAsync(userId, cancellationToken))
            .FirstOrDefault(candidate => candidate.Id == groupId);
        return group ?? throw new NotFoundException("not_found", "Recurso não encontrado");
    }
}
