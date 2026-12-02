namespace Questify.Domain.ValueObjects;

public sealed record ActivityDraft(
    Guid OwnerUserId,
    Guid CreatedByUserId,
    string Title,
    string? Description,
    ActivityCategory Category,
    Weight Weight,
    Difficulty Difficulty,
    int? EstimatedDurationMinutes,
    int XpReward,
    RecurrenceRule RecurrenceRule);
