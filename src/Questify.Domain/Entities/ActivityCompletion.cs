using System.Diagnostics.CodeAnalysis;
using Questify.Domain.ValueObjects;

namespace Questify.Domain.Entities;

public sealed class ActivityCompletion
{
    private ActivityCompletion()
    {
    }

    public Guid Id { get; private set; }

    public Guid ActivityId { get; private set; }

    public Guid UserId { get; private set; }

    public DateOnly OccurrenceDate { get; private set; }

    public DateTime CompletedAt { get; private set; }

    public DateOnly CompletedOnLocalDate { get; private set; }

    public int XpAwarded { get; private set; }

    public int? DurationMinutesSnapshot { get; private set; }

    public ActivityCategory CategorySnapshot { get; private set; }

    public DateTime CreatedAt { get; private set; }

    [SuppressMessage(
        "Major Code Smell",
        "S107:Methods should not have too many parameters",
        Justification = "Factory signature is defined by the phase-4 persistence contract.")]
    public static ActivityCompletion Create(
        Guid activityId,
        Guid userId,
        DateOnly occurrenceDate,
        DateTimeOffset completedAt,
        DateOnly completedOnLocalDate,
        int xpAwarded,
        int? durationMinutesSnapshot,
        ActivityCategory categorySnapshot)
    {
        ValidateIds(activityId, userId);
        ArgumentOutOfRangeException.ThrowIfNegative(xpAwarded);
        ValidateDuration(durationMinutesSnapshot);
        ValidateCategory(categorySnapshot);

        var utcCompletedAt = completedAt.UtcDateTime;
        return new ActivityCompletion
        {
            Id = Guid.NewGuid(),
            ActivityId = activityId,
            UserId = userId,
            OccurrenceDate = occurrenceDate,
            CompletedAt = utcCompletedAt,
            CompletedOnLocalDate = completedOnLocalDate,
            XpAwarded = xpAwarded,
            DurationMinutesSnapshot = durationMinutesSnapshot,
            CategorySnapshot = categorySnapshot,
            CreatedAt = utcCompletedAt
        };
    }

    private static void ValidateIds(Guid activityId, Guid userId)
    {
        if (activityId == Guid.Empty)
        {
            throw new ArgumentException("A atividade é obrigatória.", nameof(activityId));
        }

        if (userId == Guid.Empty)
        {
            throw new ArgumentException("O usuário é obrigatório.", nameof(userId));
        }
    }

    private static void ValidateDuration(int? durationMinutesSnapshot)
    {
        if (durationMinutesSnapshot is < 1 or > 1440)
        {
            throw new ArgumentOutOfRangeException(
                nameof(durationMinutesSnapshot),
                "A duração deve estar entre 1 e 1440 minutos.");
        }
    }

    private static void ValidateCategory(ActivityCategory categorySnapshot)
    {
        if (!Enum.IsDefined(categorySnapshot))
        {
            throw new ArgumentException("A categoria é inválida.", nameof(categorySnapshot));
        }
    }
}
