using System.Diagnostics.CodeAnalysis;
using Questify.Domain.ValueObjects;

namespace Questify.Domain.Entities;

public sealed class XpTransaction
{
    private XpTransaction()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public XpTransactionType Type { get; private set; }

    public int Amount { get; private set; }

    public Guid? SourceCompletionId { get; private set; }

    public Guid? SourceAchievementId { get; private set; }

    public DateTime OccurredAt { get; private set; }

    [SuppressMessage(
        "Major Code Smell",
        "S107:Methods should not have too many parameters",
        Justification = "Factory signature is defined by the phase-4 persistence contract.")]
    public static XpTransaction CreateActivityCompletion(
        Guid userId,
        Guid completionId,
        int amount,
        DateTimeOffset occurredAt)
    {
        ValidateIds(userId, completionId);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(amount, 0);

        return new XpTransaction
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Type = XpTransactionType.ActivityCompletion,
            Amount = amount,
            SourceCompletionId = completionId,
            SourceAchievementId = null,
            OccurredAt = occurredAt.UtcDateTime
        };
    }

    private static void ValidateIds(Guid userId, Guid completionId)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("O usuário é obrigatório.", nameof(userId));
        }

        if (completionId == Guid.Empty)
        {
            throw new ArgumentException("A conclusão é obrigatória.", nameof(completionId));
        }
    }
}
