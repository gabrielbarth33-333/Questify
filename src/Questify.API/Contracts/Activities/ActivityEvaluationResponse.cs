namespace Questify.API.Contracts.Activities;

public sealed record ActivityEvaluationResponse(
    int RequestedWeight,
    int RequestedDifficulty,
    int AcceptedWeight,
    int AcceptedDifficulty,
    bool WasAdjusted,
    string Justification,
    decimal? Confidence,
    string Provider,
    string ModelId,
    string CriteriaVersion,
    string InputHash,
    int XpRewardCalculated);
