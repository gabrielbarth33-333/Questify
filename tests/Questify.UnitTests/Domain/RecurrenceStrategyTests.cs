using Questify.Domain.Services;
using Questify.Domain.ValueObjects;
using Xunit;

namespace Questify.UnitTests.Domain;

public sealed class RecurrenceStrategyTests
{
    [Theory]
    [InlineData(2026, 12, 1, true)]
    [InlineData(2026, 12, 2, true)]
    [InlineData(2026, 11, 30, false)]
    public void DailyStrategy_MatchesDatesFromStart(int year, int month, int day, bool expected)
    {
        var rule = CreateRule(RecurrenceType.Daily, new DateOnly(2026, 12, 1));

        Assert.Equal(expected, new DailyRecurrenceStrategy().IsOccurrenceOn(rule, new DateOnly(year, month, day)));
    }

    [Theory]
    [InlineData(2026, 12, 1, true)]
    [InlineData(2026, 12, 2, false)]
    [InlineData(2026, 11, 30, false)]
    public void NoneStrategy_OnlyMatchesStartDate(int year, int month, int day, bool expected)
    {
        var rule = CreateRule(RecurrenceType.None, new DateOnly(2026, 12, 1));

        Assert.Equal(expected, new NoneRecurrenceStrategy().IsOccurrenceOn(rule, new DateOnly(year, month, day)));
    }

    [Fact]
    public void NoneStrategy_GetOccurrencesReturnsOnlyStartDateWhenIncluded()
    {
        var rule = CreateRule(RecurrenceType.None, new DateOnly(2026, 12, 2));

        Assert.Equal(
            [new DateOnly(2026, 12, 2)],
            new NoneRecurrenceStrategy().GetOccurrences(
                rule,
                new DateOnly(2026, 12, 1),
                new DateOnly(2026, 12, 3)));
    }

    [Fact]
    public void DailyStrategy_StopsAtEndDate()
    {
        var rule = RecurrenceRule.Create(
            RecurrenceType.Daily,
            new DateOnly(2026, 12, 1),
            new DateOnly(2026, 12, 2),
            null,
            null,
            new DateOnly(2026, 12, 1));

        var strategy = new DailyRecurrenceStrategy();

        Assert.True(strategy.IsOccurrenceOn(rule, new DateOnly(2026, 12, 2)));
        Assert.False(strategy.IsOccurrenceOn(rule, new DateOnly(2026, 12, 3)));
    }

    [Theory]
    [InlineData(2026, 12, 1, true)]
    [InlineData(2026, 12, 2, false)]
    [InlineData(2026, 12, 7, true)]
    [InlineData(2026, 12, 8, true)]
    [InlineData(2026, 12, 21, true)]
    public void WeeklyStrategy_MatchesConfiguredDaysWithinRange(int year, int month, int day, bool expected)
    {
        var rule = CreateRule(
            RecurrenceType.Weekly,
            new DateOnly(2026, 12, 1),
            days: [DayOfWeek.Monday, DayOfWeek.Tuesday]);

        Assert.Equal(expected, new WeeklyRecurrenceStrategy().IsOccurrenceOn(rule, new DateOnly(year, month, day)));
    }

    [Theory]
    [InlineData(1, 0.90)]
    [InlineData(2, 0.80)]
    [InlineData(3, 0.80)]
    [InlineData(4, 0.70)]
    [InlineData(6, 0.70)]
    [InlineData(7, 0.60)]
    public void WeeklyStrategy_XpFactorDependsOnSelectedDayCount(int dayCount, decimal expected)
    {
        var days = Enum.GetValues<DayOfWeek>().Take(dayCount);
        var rule = CreateRule(RecurrenceType.Weekly, new DateOnly(2026, 12, 1), days: days);

        Assert.Equal(expected, new WeeklyRecurrenceStrategy().XpFactor(rule));
    }

    [Theory]
    [InlineData(2026, 2, 28, true)]
    [InlineData(2026, 2, 27, false)]
    [InlineData(2026, 4, 30, true)]
    [InlineData(2026, 4, 29, false)]
    [InlineData(2026, 12, 31, true)]
    [InlineData(2026, 12, 30, false)]
    [InlineData(2028, 2, 29, true)]
    public void MonthlyStrategy_ClampsDayToLastDayOfMonth(int year, int month, int day, bool expected)
    {
        var rule = CreateRule(RecurrenceType.Monthly, new DateOnly(2026, 1, 1), dayOfMonth: 31);

        Assert.Equal(expected, new MonthlyRecurrenceStrategy().IsOccurrenceOn(rule, new DateOnly(year, month, day)));
    }

    [Theory]
    [InlineData(29, 2026, 2, 28, true)]
    [InlineData(30, 2026, 4, 30, true)]
    [InlineData(31, 2026, 2, 28, true)]
    public void MonthlyStrategy_ClampsConfiguredDays29To31(
        int configuredDay,
        int year,
        int month,
        int actualDay,
        bool expected)
    {
        var rule = CreateRule(RecurrenceType.Monthly, new DateOnly(2026, 1, 1), dayOfMonth: configuredDay);

        Assert.Equal(expected, new MonthlyRecurrenceStrategy().IsOccurrenceOn(rule, new DateOnly(year, month, actualDay)));
    }

    [Fact]
    public void Strategies_RespectEndDate()
    {
        var rule = RecurrenceRule.Create(
            RecurrenceType.Weekly,
            new DateOnly(2026, 12, 1),
            new DateOnly(2026, 12, 7),
            [DayOfWeek.Tuesday],
            null,
            new DateOnly(2026, 12, 1));

        Assert.True(new WeeklyRecurrenceStrategy().IsOccurrenceOn(rule, new DateOnly(2026, 12, 1)));
        Assert.False(new WeeklyRecurrenceStrategy().IsOccurrenceOn(rule, new DateOnly(2026, 12, 8)));
    }

    [Fact]
    public void GetOccurrences_IsInclusiveAndRejectsInvalidIntervals()
    {
        var rule = CreateRule(RecurrenceType.Daily, new DateOnly(2026, 12, 2));
        var strategy = new DailyRecurrenceStrategy();

        Assert.Equal(
            [new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 4)],
            strategy.GetOccurrences(rule, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 4)));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => strategy.GetOccurrences(rule, new DateOnly(2026, 12, 4), new DateOnly(2026, 12, 1)));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => strategy.GetOccurrences(rule, new DateOnly(2026, 12, 1), new DateOnly(2027, 2, 1)));
    }

    [Theory]
    [InlineData(RecurrenceType.None, 1.00)]
    [InlineData(RecurrenceType.Daily, 0.60)]
    [InlineData(RecurrenceType.Monthly, 1.00)]
    public void Resolver_ReturnsStrategyWithExpectedXpFactor(RecurrenceType type, decimal expected)
    {
        var rule = CreateRule(type, new DateOnly(2026, 12, 1), null, type == RecurrenceType.Monthly ? 15 : null);

        Assert.Equal(expected, RecurrenceStrategyResolver.Resolve(type).XpFactor(rule));
    }

    [Fact]
    public void Resolver_RejectsInvalidType()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RecurrenceStrategyResolver.Resolve((RecurrenceType)99));
    }

    [Theory]
    [InlineData(RecurrenceType.None, typeof(NoneRecurrenceStrategy))]
    [InlineData(RecurrenceType.Daily, typeof(DailyRecurrenceStrategy))]
    [InlineData(RecurrenceType.Weekly, typeof(WeeklyRecurrenceStrategy))]
    [InlineData(RecurrenceType.Monthly, typeof(MonthlyRecurrenceStrategy))]
    public void Resolver_ReturnsStrategyForEachDefinedType(RecurrenceType type, Type expectedType)
    {
        Assert.IsType(expectedType, RecurrenceStrategyResolver.Resolve(type));
    }

    [Fact]
    public void Strategy_RejectsRuleOfAnotherType()
    {
        var rule = CreateRule(RecurrenceType.Daily, new DateOnly(2026, 12, 1));

        Assert.Throws<ArgumentException>(() => new WeeklyRecurrenceStrategy().IsOccurrenceOn(rule, rule.StartDate));
    }

    private static RecurrenceRule CreateRule(
        RecurrenceType type,
        DateOnly startDate,
        IEnumerable<DayOfWeek>? days = null,
        int? dayOfMonth = null)
    {
        return RecurrenceRule.Create(type, startDate, null, days, dayOfMonth, startDate);
    }
}
