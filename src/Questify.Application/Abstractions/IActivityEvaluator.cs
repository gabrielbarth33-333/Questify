using Questify.Application.DTOs;

namespace Questify.Application.Abstractions;

public interface IActivityEvaluator
{
    Task<ActivityEvaluationResult> EvaluateAsync(
        ActivityEvaluationRequest request,
        CancellationToken cancellationToken);
}
