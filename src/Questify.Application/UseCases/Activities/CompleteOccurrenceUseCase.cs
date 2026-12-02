using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Domain.Events;

namespace Questify.Application.UseCases.Activities;

public sealed class CompleteOccurrenceUseCase
{
    private readonly CompletionPreparation _preparation;
    private readonly CompletionRetryService _retryService;
    private readonly IEventDispatcher _eventDispatcher;

    public CompleteOccurrenceUseCase(
        CompletionPreparation preparation,
        CompletionRetryService retryService,
        IEventDispatcher eventDispatcher)
    {
        _preparation = preparation ?? throw new ArgumentNullException(nameof(preparation));
        _retryService = retryService ?? throw new ArgumentNullException(nameof(retryService));
        _eventDispatcher = eventDispatcher ?? throw new ArgumentNullException(nameof(eventDispatcher));
    }

    public async Task<CompletionResponse> ExecuteAsync(
        CompleteOccurrenceCommand command,
        CancellationToken cancellationToken)
    {
        var context = await _preparation.PrepareAsync(command, cancellationToken);
        var response = await _retryService.ExecuteAsync(context, cancellationToken);
        await PublishAsync(context, response, cancellationToken);
        return response;
    }

    private Task PublishAsync(
        CompletionContext context,
        CompletionResponse response,
        CancellationToken cancellationToken) =>
        _eventDispatcher.PublishAsync(
            new ActivityCompleted(
                response.ActivityId,
                context.UserId,
                response.CompletionId,
                response.OccurrenceDate,
                response.XpAwarded,
                context.Timing.LocalDate),
            cancellationToken);
}
