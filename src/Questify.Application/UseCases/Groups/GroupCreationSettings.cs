using Questify.Application.Options;

namespace Questify.Application.UseCases.Groups;

public sealed class GroupCreationSettings(
    TimeProvider timeProvider,
    GroupLimitsOptions limits)
{
    public TimeProvider TimeProvider { get; } = timeProvider;

    public GroupLimitsOptions Limits { get; } = limits;
}
