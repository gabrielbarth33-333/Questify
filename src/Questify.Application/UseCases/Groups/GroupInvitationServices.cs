using Questify.Domain.Interfaces;
using Questify.Application.Options;

namespace Questify.Application.UseCases.Groups;

public sealed class GroupInvitationServices(
    IUserRepository userRepository,
    TimeProvider timeProvider,
    GroupLimitsOptions limits)
{
    public IUserRepository UserRepository { get; } = userRepository;

    public TimeProvider TimeProvider { get; } = timeProvider;

    public GroupLimitsOptions Limits { get; } = limits;
}
