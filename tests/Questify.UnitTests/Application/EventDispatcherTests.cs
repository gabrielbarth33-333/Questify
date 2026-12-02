using Questify.Application.Abstractions;
using Questify.Domain.Events;
using Questify.Infrastructure.Events;
using Xunit;

namespace Questify.UnitTests.Application;

public sealed class EventDispatcherTests
{
    [Fact]
    public async Task PublishAsync_WithNoHandlers_CompletesSuccessfully()
    {
        var dispatcher = new InProcessEventDispatcher();

        await dispatcher.PublishAsync(
            new ActivityCompleted(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                new DateOnly(2026, 12, 2),
                20,
                new DateOnly(2026, 12, 2)),
            CancellationToken.None);
    }

    [Fact]
    public async Task PublishAsync_InvokesHandlersInRegistrationOrder()
    {
        var calls = new List<int>();
        var dispatcher = new InProcessEventDispatcher(
        [
            (_, _) =>
            {
                calls.Add(1);
                return Task.CompletedTask;
            },
            (_, _) =>
            {
                calls.Add(2);
                return Task.CompletedTask;
            }
        ]);

        await dispatcher.PublishAsync(
            new ActivityCompleted(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                new DateOnly(2026, 12, 2),
                20,
                new DateOnly(2026, 12, 2)),
            CancellationToken.None);

        Assert.Equal([1, 2], calls);
    }

    [Fact]
    public async Task PublishAsync_SurfacesHandlerExceptions()
    {
        var expected = new InvalidOperationException("handler failed");
        var dispatcher = new InProcessEventDispatcher(
        [
            (_, _) => Task.FromException(expected)
        ]);

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            dispatcher.PublishAsync(
                new ActivityCompleted(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    new DateOnly(2026, 12, 2),
                    20,
                    new DateOnly(2026, 12, 2)),
                CancellationToken.None));

        Assert.Same(expected, actual);
    }
}
