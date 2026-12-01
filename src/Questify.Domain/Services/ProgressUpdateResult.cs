namespace Questify.Domain.Services;

public sealed record ProgressUpdateResult(
    long PreviousTotalXp,
    long CurrentTotalXp,
    int PreviousLevel,
    int CurrentLevel,
    bool LeveledUp);
