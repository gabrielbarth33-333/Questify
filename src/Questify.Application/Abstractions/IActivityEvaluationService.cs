using Questify.Application.DTOs;

namespace Questify.Application.Abstractions;

public interface IActivityEvaluationService
{
    Task<ActivityEvaluationResult> EvaluateAsync(
        ActivityEvaluationRequest request,
        CancellationToken cancellationToken);
}
