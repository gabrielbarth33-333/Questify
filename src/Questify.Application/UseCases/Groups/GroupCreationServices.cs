using Questify.Application.Abstractions;
using Questify.Domain.Interfaces;

namespace Questify.Application.UseCases.Groups;

public sealed class GroupCreationServices(
    IUserRepository userRepository,
    IEventDispatcher eventDispatcher,
    GroupCreationSettings settings)
{
    public IUserRepository UserRepository { get; } = userRepository;

    public IEventDispatcher EventDispatcher { get; } = eventDispatcher;

    public GroupCreationSettings Settings { get; } = settings;
}
