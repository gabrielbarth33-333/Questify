using Questify.Domain.Services;
using System.Globalization;
using Xunit;

namespace Questify.UnitTests.Domain;

public sealed class LevelCalculatorTests
{
    [Theory]
    [InlineData(0L, 1, 0L, 100L, 0)]
    [InlineData(99L, 1, 99L, 100L, 99)]
    [InlineData(100L, 2, 0L, 200L, 0)]
    [InlineData(299L, 2, 199L, 200L, 99.5)]
    [InlineData(300L, 3, 0L, 300L, 0)]
    [InlineData(4499L, 9, 899L, 900L, 99.89)]
    [InlineData(2801L, 8, 1L, 800L, 0.12)]
    [InlineData(4500L, 10, 0L, 1000L, 0)]
    [InlineData(495000L, 100, 0L, null, null)]
    [InlineData(1000000L, 100, 505000L, null, null)]
    public void Calculate_ReturnsCanonicalLevelProgress(
        long totalXp,
        int expectedLevel,
        long expectedXpIntoLevel,
        long? expectedXpForNextLevel,
        object? expectedPercentValue)
    {
        var result = LevelCalculator.Calculate(totalXp);
        decimal? expectedPercent = expectedPercentValue is null
            ? null
            : Convert.ToDecimal(expectedPercentValue, CultureInfo.InvariantCulture);

        Assert.Equal(expectedLevel, result.Level);
        Assert.Equal(expectedXpIntoLevel, result.XpIntoLevel);
        Assert.Equal(expectedXpForNextLevel, result.XpForNextLevel);
        Assert.Equal(expectedPercent, result.ProgressPercent);
    }

    [Fact]
    public void Calculate_RejectsNegativeXp()
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => LevelCalculator.Calculate(-1L));

        Assert.Equal("totalXp", exception.ParamName);
    }
}
