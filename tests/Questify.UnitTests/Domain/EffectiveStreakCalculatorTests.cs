using Questify.Domain.Services;
using System.Globalization;
using Xunit;

namespace Questify.UnitTests.Domain;

public sealed class EffectiveStreakCalculatorTests
{
    [Theory]
    [InlineData(4, "2026-11-28", "2026-11-28", 4)]
    [InlineData(4, "2026-11-27", "2026-11-28", 4)]
    [InlineData(4, "2026-11-26", "2026-11-28", 0)]
    [InlineData(4, null, "2026-11-28", 0)]
    public void Calculate_ReturnsEffectiveStreak(
        int currentStreak,
        string? lastActiveDate,
        string today,
        int expected)
    {
        DateOnly? lastDate = lastActiveDate is null
            ? null
            : ParseDate(lastActiveDate);

        var result = EffectiveStreakCalculator.Calculate(
            currentStreak,
            lastDate,
            ParseDate(today));

        Assert.Equal(expected, result);
    }

    [Fact]
    public void Calculate_RejectsNegativeCurrentStreak()
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => EffectiveStreakCalculator.Calculate(-1, ParseDate("2026-11-28"), ParseDate("2026-11-28")));

        Assert.Equal("currentStreak", exception.ParamName);
    }

    [Fact]
    public void Calculate_RejectsFutureLastActiveDate()
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => EffectiveStreakCalculator.Calculate(1, ParseDate("2026-11-29"), ParseDate("2026-11-28")));

        Assert.Equal("lastActiveDate", exception.ParamName);
    }

    private static DateOnly ParseDate(string value) =>
        DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
