using Questify.Application.DTOs;
using Questify.Application.Exceptions;

namespace Questify.Application.Validators;

public sealed class ActivityEvaluationResultValidator : IActivityEvaluationResultValidator
{
    private const int MaximumJustificationLength = 500;
    private readonly string validationErrorCode = "validation_error";

    public ActivityEvaluationResult ValidateAndNormalize(ActivityEvaluationResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var justification = Normalize(result.Justification);
        ValidateJustification(justification);
        ValidateRatings(result);
        ValidateConfidence(result.Confidence);
        var provider = Normalize(result.Provider);
        var modelId = Normalize(result.ModelId);
        var criteriaVersion = Normalize(result.CriteriaVersion);
        ValidateMetadata(provider, modelId, criteriaVersion);

        return result with
        {
            Justification = justification.Length > MaximumJustificationLength
                ? justification[..MaximumJustificationLength]
                : justification,
            Provider = provider,
            ModelId = modelId,
            CriteriaVersion = criteriaVersion
        };
    }

    private void ValidateJustification(string justification)
    {
        if (justification.Length == 0)
        {
            throw InvalidResult("A justificativa é obrigatória.");
        }
    }

    private void ValidateRatings(ActivityEvaluationResult result)
    {
        if (result.RecommendedWeight is < 1 or > 5)
        {
            throw InvalidResult("O peso recomendado deve estar entre 1 e 5.");
        }

        if (result.RecommendedDifficulty is < 1 or > 5)
        {
            throw InvalidResult("A dificuldade recomendada deve estar entre 1 e 5.");
        }
    }

    private void ValidateConfidence(decimal? confidence)
    {
        if (confidence is < 0 or > 1)
        {
            throw InvalidResult("A confiança deve estar entre 0 e 1.");
        }
    }

    private void ValidateMetadata(string provider, string modelId, string criteriaVersion)
    {
        if (provider.Length == 0 || modelId.Length == 0 || criteriaVersion.Length == 0)
        {
            throw InvalidResult("Provider, modelId e criteriaVersion são obrigatórios.");
        }
    }

    private ValidationException InvalidResult(string message) =>
        new(validationErrorCode, message);

    private static string Normalize(string? value) => value?.Trim() ?? string.Empty;
}
