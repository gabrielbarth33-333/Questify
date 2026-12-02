using Questify.Application.DTOs;

namespace Questify.Application.Validators;

public interface IActivityEvaluationResultValidator
{
    ActivityEvaluationResult ValidateAndNormalize(ActivityEvaluationResult result);
}
