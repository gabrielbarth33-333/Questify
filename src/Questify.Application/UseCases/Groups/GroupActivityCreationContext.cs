using Questify.Application.Abstractions;
using Questify.Application.Options;

namespace Questify.Application.UseCases.Groups;

public sealed class GroupActivityCreationContext(
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    GroupLimitsOptions limits)
{
    public ICurrentUser CurrentUser { get; } = currentUser;

    public TimeProvider TimeProvider { get; } = timeProvider;

    public GroupLimitsOptions Limits { get; } = limits;
}
