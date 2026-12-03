using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Questify.API.Contracts.Groups;
using ApplicationDtos = Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.UseCases.Groups;

namespace Questify.API.Controllers;

[ApiController]
[Route("api/v1/groups")]
[Authorize]
[SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
    Justification = "Controller dependencies are explicit by endpoint.")]
public sealed class GroupsController(
    GroupReadUseCases reads,
    GroupWriteUseCases writes,
    GroupInvitationUseCases invitations) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<GroupResponse>> Create(
        [FromBody] CreateGroupRequest request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            throw new ValidationException("validation_error", "Payload inválido.");
        }
        var result = await writes.CreateAsync(
            new ApplicationDtos.CreateGroupCommand(
                request.Name ?? string.Empty,
                request.Description,
                request.TimeZoneId ?? string.Empty),
            cancellationToken);
        var response = Map(result);
        return CreatedAtAction(nameof(Get), new { id = response.Id }, response);
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<GroupResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<GroupResponse>>> List(CancellationToken cancellationToken) =>
        Ok((await reads.ListAsync(cancellationToken)).Select(Map).ToArray());

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GroupResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(Map(await reads.GetAsync(id, cancellationToken)));

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<GroupResponse>> Update(
        Guid id,
        [FromBody] UpdateGroupRequest request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            throw new ValidationException("validation_error", "Payload inválido.");
        }
        var result = await writes.UpdateAsync(
            id,
            new ApplicationDtos.UpdateGroupCommand(
                request.Name ?? string.Empty,
                request.Description,
                request.TimeZoneId ?? string.Empty),
            cancellationToken);
        return Ok(Map(result));
    }

    [HttpPost("{id:guid}/archive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Archive(Guid id, CancellationToken cancellationToken)
    {
        await writes.ArchiveAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}/members")]
    [ProducesResponseType(typeof(IReadOnlyList<GroupMemberResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<GroupMemberResponse>>> Members(
        Guid id, CancellationToken cancellationToken) =>
        Ok((await reads.MembersAsync(id, cancellationToken)).Select(Map).ToArray());

    [HttpDelete("{id:guid}/members/{userId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RemoveMember(
        Guid id, Guid userId, CancellationToken cancellationToken)
    {
        await writes.RemoveMemberAsync(id, userId, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/leave")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Leave(Guid id, CancellationToken cancellationToken)
    {
        await writes.LeaveAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/invitations")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> SendInvitation(
        Guid id,
        [FromBody] SendInvitationRequest request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            throw new ValidationException("validation_error", "Payload inválido.");
        }
        await invitations.SendAsync(
            new ApplicationDtos.SendGroupInvitationCommand(
                id,
                request.UsernameOrEmail ?? string.Empty),
            cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}/invitations")]
    [ProducesResponseType(typeof(IReadOnlyList<GroupInvitationResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<GroupInvitationResponse>>> Invitations(
        Guid id, CancellationToken cancellationToken) =>
        Ok((await reads.InvitationsAsync(id, cancellationToken)).Select(Map).ToArray());

    [HttpPost("{id:guid}/invitations/{invitationId:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CancelInvitation(
        Guid id, Guid invitationId, CancellationToken cancellationToken)
    {
        await invitations.CancelAsync(id, invitationId, cancellationToken);
        return NoContent();
    }

    private static GroupResponse Map(Application.DTOs.GroupResponse result) =>
        new(result.Id, result.Name, result.Description, result.TimeZoneId,
            result.LeaderUserId, result.CreatedAt, result.UpdatedAt);

    private static GroupMemberResponse Map(Application.DTOs.GroupMemberResponse result) =>
        new(result.UserId, result.Username, result.DisplayName, result.Role, result.JoinedAt);

    private static GroupInvitationResponse Map(Application.DTOs.GroupInvitationResponse result) =>
        new(result.Id, result.GroupId, result.GroupName, result.InvitedUserId,
            result.InvitedUsername, result.Status, result.CreatedAt, result.ExpiresAt, result.RespondedAt);
}
