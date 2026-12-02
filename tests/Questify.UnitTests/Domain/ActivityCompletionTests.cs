using Questify.Domain.Entities;
using Questify.Domain.ValueObjects;
using Xunit;

namespace Questify.UnitTests.Domain;

public sealed class ActivityCompletionTests
{
    [Fact]
    public void Create_WithZeroXp_PreservesCompletionWithoutCreatingTransaction()
    {
        var completion = ActivityCompletion.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new DateOnly(2026, 12, 2),
            new DateTimeOffset(2026, 12, 2, 23, 0, 0, TimeSpan.Zero),
            new DateOnly(2026, 12, 2),
            0,
            30,
            ActivityCategory.Studies);

        Assert.Equal(0, completion.XpAwarded);
        Assert.Equal(ActivityCategory.Studies, completion.CategorySnapshot);
    }

    [Fact]
    public void Create_StoresProvidedTimestampAsUtc()
    {
        var completedAt = new DateTimeOffset(2026, 12, 2, 20, 0, 0, TimeSpan.FromHours(-3));

        var completion = ActivityCompletion.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new DateOnly(2026, 12, 2),
            completedAt,
            new DateOnly(2026, 12, 2),
            10,
            null,
            ActivityCategory.Work);

        Assert.Equal(completedAt.UtcDateTime, completion.CompletedAt);
        Assert.Equal(completedAt.UtcDateTime, completion.CreatedAt);
    }
}
