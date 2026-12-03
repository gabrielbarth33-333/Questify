using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Questify.API.Contracts.Groups;
using Questify.Application.UseCases.Groups;

namespace Questify.API.Controllers;

[ApiController]
[Route("api/v1/users/me/invitations")]
[Authorize]
public sealed class UserInvitationsController(
    ListReceivedInvitationsUseCase listInvitations,
    AcceptGroupInvitationUseCase acceptInvitation,
    DeclineGroupInvitationUseCase declineInvitation) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<GroupInvitationResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<GroupInvitationResponse>>> List(
        CancellationToken cancellationToken) =>
        Ok((await listInvitations.ExecuteAsync(cancellationToken)).Select(Map).ToArray());

    [HttpPost("{invitationId:guid}/accept")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Accept(Guid invitationId, CancellationToken cancellationToken)
    {
        await acceptInvitation.ExecuteAsync(invitationId, cancellationToken);
        return NoContent();
    }

    [HttpPost("{invitationId:guid}/decline")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Decline(Guid invitationId, CancellationToken cancellationToken)
    {
        await declineInvitation.ExecuteAsync(invitationId, cancellationToken);
        return NoContent();
    }

    private static GroupInvitationResponse Map(Application.DTOs.GroupInvitationResponse result) =>
        new(result.Id, result.GroupId, result.GroupName, result.InvitedUserId,
            result.InvitedUsername, result.Status, result.CreatedAt, result.ExpiresAt, result.RespondedAt);
}
