using System.Diagnostics.CodeAnalysis;
using Questify.Application.Abstractions;
using Questify.Application.Options;

namespace Questify.Application.UseCases.Groups;

[SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
    Justification = "The acceptance workflow dependencies are grouped behind one service.")]
public sealed class GroupAcceptanceServices(
    IGroupRepository groupRepository,
    IEventDispatcher eventDispatcher,
    TimeProvider timeProvider,
    GroupLimitsOptions limits)
{
    public IGroupRepository GroupRepository { get; } = groupRepository;

    public IEventDispatcher EventDispatcher { get; } = eventDispatcher;

    public TimeProvider TimeProvider { get; } = timeProvider;

    public GroupLimitsOptions Limits { get; } = limits;
}
