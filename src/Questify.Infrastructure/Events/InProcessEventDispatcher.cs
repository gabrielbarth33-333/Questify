using Questify.Application.Abstractions;

namespace Questify.Infrastructure.Events;

public sealed class InProcessEventDispatcher : IEventDispatcher
{
    private readonly IReadOnlyList<Func<object, CancellationToken, Task>> _handlers;

    public InProcessEventDispatcher(
        IEnumerable<Func<object, CancellationToken, Task>>? handlers = null)
    {
        _handlers = handlers?.ToArray() ?? [];
    }

    public async Task PublishAsync<TEvent>(
        TEvent domainEvent,
        CancellationToken cancellationToken)
    {
        foreach (var handler in _handlers)
        {
            await handler(domainEvent!, cancellationToken);
        }
    }
}
