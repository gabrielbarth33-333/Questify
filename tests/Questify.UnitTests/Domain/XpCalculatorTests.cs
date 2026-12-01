using Questify.Domain.Services;
using Questify.Domain.ValueObjects;
using Xunit;

namespace Questify.UnitTests.Domain;

public sealed class XpCalculatorTests
{
    [Theory]
    [InlineData(1, 1, RecurrenceType.Daily, 0, 6)]
    [InlineData(1, 2, RecurrenceType.Daily, 0, 8)]
    [InlineData(3, 3, RecurrenceType.None, 0, 45)]
    [InlineData(3, 2, RecurrenceType.Weekly, 3, 30)]
    [InlineData(2, 4, RecurrenceType.Weekly, 1, 32)]
    [InlineData(4, 3, RecurrenceType.Daily, 0, 36)]
    [InlineData(5, 5, RecurrenceType.None, 0, 100)]
    [InlineData(5, 5, RecurrenceType.Monthly, 0, 100)]
    [InlineData(2, 1, RecurrenceType.Weekly, 4, 14)]
    [InlineData(4, 5, RecurrenceType.Weekly, 7, 48)]
    [InlineData(3, 4, RecurrenceType.Monthly, 0, 53)]
    public void Calculate_ReturnsDocumentedXp(
        int weight,
        int difficulty,
        RecurrenceType type,
        int weeklyDayCount,
        int expected)
    {
        var result = XpCalculator.Calculate(
            Weight.Create(weight),
            Difficulty.Create(difficulty),
            CreateRule(type, WeeklyDays(weeklyDayCount)));

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(1, 2, RecurrenceType.Daily, 0, 8)]
    [InlineData(3, 4, RecurrenceType.None, 0, 53)]
    public void Calculate_RoundsMidpointsAwayFromZero(
        int weight,
        int difficulty,
        RecurrenceType type,
        int weeklyDayCount,
        int expected)
    {
        Assert.Equal(
            expected,
            XpCalculator.Calculate(
                Weight.Create(weight),
                Difficulty.Create(difficulty),
                CreateRule(type, WeeklyDays(weeklyDayCount))));
    }

    [Fact]
    public void Calculate_AlwaysStaysBetweenSixAndOneHundred()
    {
        foreach (var weight in Enumerable.Range(1, 5))
        foreach (var difficulty in Enumerable.Range(1, 5))
        foreach (var rule in ValidRulesWithAllFactors())
        {
            var xp = XpCalculator.Calculate(
                Weight.Create(weight),
                Difficulty.Create(difficulty),
                rule);

            Assert.InRange(xp, 6, 100);
        }
    }

    [Fact]
    public void Calculate_IsMonotonicForWeight()
    {
        foreach (var difficulty in Enumerable.Range(1, 5))
        foreach (var rule in ValidRulesWithAllFactors())
        {
            var previous = 0;
            foreach (var weight in Enumerable.Range(1, 5))
            {
                var xp = XpCalculator.Calculate(
                    Weight.Create(weight),
                    Difficulty.Create(difficulty),
                    rule);

                Assert.True(xp >= previous);
                previous = xp;
            }
        }
    }

    [Fact]
    public void Calculate_IsMonotonicForDifficulty()
    {
        foreach (var weight in Enumerable.Range(1, 5))
        foreach (var rule in ValidRulesWithAllFactors())
        {
            var previous = 0;
            foreach (var difficulty in Enumerable.Range(1, 5))
            {
                var xp = XpCalculator.Calculate(
                    Weight.Create(weight),
                    Difficulty.Create(difficulty),
                    rule);

                Assert.True(xp >= previous);
                previous = xp;
            }
        }
    }

    private static IEnumerable<RecurrenceRule> ValidRulesWithAllFactors()
    {
        yield return CreateRule(RecurrenceType.None);
        yield return CreateRule(RecurrenceType.Daily);
        yield return CreateRule(RecurrenceType.Monthly);
        yield return CreateRule(RecurrenceType.Weekly, [DayOfWeek.Monday]);
        yield return CreateRule(RecurrenceType.Weekly, [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday]);
        yield return CreateRule(
            RecurrenceType.Weekly,
            [
                DayOfWeek.Monday,
                DayOfWeek.Tuesday,
                DayOfWeek.Wednesday,
                DayOfWeek.Thursday
            ]);
        yield return CreateRule(
            RecurrenceType.Weekly,
            [
                DayOfWeek.Monday,
                DayOfWeek.Tuesday,
                DayOfWeek.Wednesday,
                DayOfWeek.Thursday,
                DayOfWeek.Friday,
                DayOfWeek.Saturday,
                DayOfWeek.Sunday
            ]);
    }

    private static RecurrenceRule CreateRule(
        RecurrenceType type,
        IEnumerable<DayOfWeek>? days = null)
    {
        var date = new DateOnly(2026, 12, 1);
        return RecurrenceRule.Create(
            type,
            date,
            null,
            days ?? (type == RecurrenceType.Weekly ? [DayOfWeek.Monday] : null),
            type == RecurrenceType.Monthly ? 15 : null,
            date);
    }

    private static IEnumerable<DayOfWeek>? WeeklyDays(int count) =>
        count == 0 ? null : Enum.GetValues<DayOfWeek>().Take(count);
}
