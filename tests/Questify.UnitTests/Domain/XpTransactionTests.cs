using Questify.Domain.Entities;
using Questify.Domain.ValueObjects;
using Xunit;

namespace Questify.UnitTests.Domain;

public sealed class XpTransactionTests
{
    [Fact]
    public void CreateActivityCompletion_RejectsNonPositiveAmount()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            XpTransaction.CreateActivityCompletion(
                Guid.NewGuid(),
                Guid.NewGuid(),
                0,
                new DateTimeOffset(2026, 12, 2, 23, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void CreateActivityCompletion_CreatesActivityCompletionTransaction()
    {
        var userId = Guid.NewGuid();
        var completionId = Guid.NewGuid();
        var occurredAt = new DateTimeOffset(2026, 12, 2, 23, 0, 0, TimeSpan.Zero);

        var transaction = XpTransaction.CreateActivityCompletion(
            userId,
            completionId,
            25,
            occurredAt);

        Assert.Equal(userId, transaction.UserId);
        Assert.Equal(completionId, transaction.SourceCompletionId);
        Assert.Equal(25, transaction.Amount);
        Assert.Equal(XpTransactionType.ActivityCompletion, transaction.Type);
        Assert.Equal(occurredAt.UtcDateTime, transaction.OccurredAt);
    }
}
