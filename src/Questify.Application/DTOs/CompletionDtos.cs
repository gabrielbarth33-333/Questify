using Questify.Domain.ValueObjects;

namespace Questify.Application.DTOs;

public sealed record CompleteOccurrenceCommand(Guid ActivityId);

public sealed record CompletionResponse(
    Guid CompletionId,
    Guid ActivityId,
    DateOnly OccurrenceDate,
    DateTime CompletedAt,
    int XpAwarded,
    bool XpCappedByDailyLimit,
    long TotalXp,
    int Level,
    bool LeveledUp,
    int CurrentStreak);

public sealed record CompletionHistoryItem(
    Guid CompletionId,
    Guid ActivityId,
    DateOnly OccurrenceDate,
    DateTime CompletedAt,
    DateOnly CompletedOnLocalDate,
    int XpAwarded,
    int? DurationMinutesSnapshot,
    ActivityCategory CategorySnapshot);

public sealed record XpTransactionHistoryItem(
    Guid TransactionId,
    XpTransactionType Type,
    int Amount,
    Guid? SourceCompletionId,
    DateTime OccurredAt);
