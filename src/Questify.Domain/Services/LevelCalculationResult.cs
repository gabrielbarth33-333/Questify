namespace Questify.Domain.Services;

public sealed record LevelCalculationResult(
    int Level,
    long XpIntoLevel,
    long? XpForNextLevel,
    decimal? ProgressPercent);
