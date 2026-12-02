using Questify.Application.Abstractions;
using Questify.Domain.Interfaces;

namespace Questify.Application.UseCases.Activities;

public sealed class ActivityUpdateServices(
    IUserRepository userRepository,
    IActivityEvaluationService evaluationService)
{
    public IUserRepository UserRepository { get; } = userRepository;

    public IActivityEvaluationService EvaluationService { get; } = evaluationService;
}
