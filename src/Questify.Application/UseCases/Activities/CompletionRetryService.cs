using Questify.Application.DTOs;
using Questify.Application.Exceptions;

namespace Questify.Application.UseCases.Activities;

public sealed class CompletionRetryService(CompletionPersistence persistence)
{
    private const int MaximumAttempts = 3;
    private const string ConcurrencyConflictCode = "concurrency_conflict";
    private const string ConcurrencyConflictMessage =
        "Não foi possível concluir a ocorrência devido a um conflito de concorrência.";
    private readonly CompletionPersistence _persistence =
        persistence ?? throw new ArgumentNullException(nameof(persistence));

    public async Task<CompletionResponse> ExecuteAsync(
        CompletionContext context,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= MaximumAttempts; attempt++)
        {
            try
            {
                return await _persistence.ExecuteAsync(context, cancellationToken);
            }
            catch (ConflictException exception) when (exception.Code == ConcurrencyConflictCode)
            {
                if (attempt == MaximumAttempts)
                {
                    throw new ConflictException(
                        ConcurrencyConflictCode,
                        ConcurrencyConflictMessage);
                }
            }
        }

        throw new InvalidOperationException("The completion retry loop did not produce a response.");
    }
}
