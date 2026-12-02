using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Validators;

namespace Questify.Application.Services;

public sealed class ActivityEvaluationService(
    IActivityEvaluator evaluator,
    IActivityEvaluationResultValidator validator) : IActivityEvaluationService
{
    public async Task<ActivityEvaluationResult> EvaluateAsync(
        ActivityEvaluationRequest request,
        CancellationToken cancellationToken)
    {
        var evaluated = await evaluator.EvaluateAsync(request, cancellationToken);
        return validator.ValidateAndNormalize(evaluated);
    }
}
