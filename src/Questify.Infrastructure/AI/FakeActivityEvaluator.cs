using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.Validators;

namespace Questify.Infrastructure.AI;

public sealed class FakeActivityEvaluator : IActivityEvaluator
{
    private const string Provider = "Fake";
    private const string ModelId = "fake-1";
    private const string CriteriaVersion = "v1";
    private static readonly ActivityEvaluationResultValidator Validator = new();

    public Task<ActivityEvaluationResult> EvaluateAsync(
        ActivityEvaluationRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (request.Title.Contains("[[falha]]", StringComparison.Ordinal))
        {
            throw new ExternalServiceUnavailableException(
                "ai_evaluation_unavailable",
                "O avaliador de atividades está indisponível.");
        }

        var adjusted = request.Title.Contains("[[ajustar]]", StringComparison.Ordinal);
        var weight = adjusted ? Math.Max(1, request.RequestedWeight - 1) : request.RequestedWeight;
        var difficulty = adjusted ? Math.Min(5, request.RequestedDifficulty + 1) : request.RequestedDifficulty;
        var justification = adjusted
            ? "Peso e dificuldade ajustados deterministicamente pelo Fake."
            : "Peso e dificuldade preservados pelo Fake.";

        var result = Validator.ValidateAndNormalize(new ActivityEvaluationResult(
            weight,
            difficulty,
            justification,
            1m,
            Provider,
            ModelId,
            CriteriaVersion));

        return Task.FromResult(result);
    }
}
