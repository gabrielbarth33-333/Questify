using Questify.Domain.Exceptions;
using Questify.Domain.ValueObjects;
using Xunit;

namespace Questify.UnitTests.Domain.ValueObjects;

public sealed class RecurrenceRuleTests
{
    [Fact]
    public void CreateDaily_DefaultsToEmptyDaysAndNoDayOfMonth()
    {
        var rule = RecurrenceRule.Create(
            RecurrenceType.Daily,
            new DateOnly(2026, 12, 1),
            null,
            null,
            null,
            new DateOnly(2026, 12, 1));

        Assert.Equal(RecurrenceType.Daily, rule.Type);
        Assert.Equal(new DateOnly(2026, 12, 1), rule.StartDate);
        Assert.Empty(rule.DaysOfWeek);
        Assert.Null(rule.DayOfMonth);
    }

    [Fact]
    public void CreateWeekly_SortsDaysAndRejectsDuplicateInputs()
    {
        var rule = RecurrenceRule.Create(
            RecurrenceType.Weekly,
            new DateOnly(2026, 12, 1),
            null,
            [DayOfWeek.Friday, DayOfWeek.Monday],
            null,
            new DateOnly(2026, 12, 1));

        Assert.Equal([DayOfWeek.Monday, DayOfWeek.Friday], rule.DaysOfWeek.ToArray());
    }

    [Theory]
    [InlineData((RecurrenceType)99)]
    public void Create_RejectsInvalidTypes(RecurrenceType type)
    {
        var exception = Assert.Throws<DomainException>(() =>
            RecurrenceRule.Create(type, new DateOnly(2026, 12, 1), null, null, null, new DateOnly(2026, 12, 1)));

        AssertInvalidRecurrence(exception);
    }

    [Fact]
    public void Create_RejectsStartDateBeforeToday()
    {
        var exception = Assert.Throws<DomainException>(() =>
            RecurrenceRule.Create(RecurrenceType.Daily, new DateOnly(2026, 11, 30), null, null, null, new DateOnly(2026, 12, 1)));

        AssertInvalidRecurrence(exception);
    }

    [Fact]
    public void Create_RejectsEndDateBeforeStartDate()
    {
        var exception = Assert.Throws<DomainException>(() =>
            RecurrenceRule.Create(RecurrenceType.Weekly, new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 9), [DayOfWeek.Monday], null, new DateOnly(2026, 12, 1)));

        AssertInvalidRecurrence(exception);
    }

    [Fact]
    public void Create_AllowsEndDateForDaily()
    {
        var rule = RecurrenceRule.Create(
            RecurrenceType.Daily,
            new DateOnly(2026, 12, 1),
            new DateOnly(2026, 12, 2),
            null,
            null,
            new DateOnly(2026, 12, 1));

        Assert.Equal(new DateOnly(2026, 12, 2), rule.EndDate);
    }

    [Fact]
    public void Create_AllowsNoneWithoutAdditionalParameters()
    {
        var rule = RecurrenceRule.Create(
            RecurrenceType.None,
            new DateOnly(2026, 12, 1),
            null,
            null,
            null,
            new DateOnly(2026, 12, 1));

        Assert.Equal(RecurrenceType.None, rule.Type);
    }

    [Theory]
    [MemberData(nameof(NoneAdditionalParameters))]
    public void Create_RejectsAdditionalParametersForNone(
        DateOnly? endDate,
        IEnumerable<DayOfWeek>? days,
        int? dayOfMonth)
    {
        var exception = Assert.Throws<DomainException>(() =>
            RecurrenceRule.Create(
                RecurrenceType.None,
                new DateOnly(2026, 12, 1),
                endDate,
                days,
                dayOfMonth,
                new DateOnly(2026, 12, 1)));

        AssertInvalidRecurrence(exception);
    }

    [Fact]
    public void Create_RejectsWeeklyWithoutDays()
    {
        var exception = Assert.Throws<DomainException>(() =>
            RecurrenceRule.Create(RecurrenceType.Weekly, new DateOnly(2026, 12, 1), null, null, null, new DateOnly(2026, 12, 1)));

        AssertInvalidRecurrence(exception);
    }

    [Fact]
    public void Create_RejectsWeeklyDuplicateDays()
    {
        var exception = Assert.Throws<DomainException>(() =>
            RecurrenceRule.Create(RecurrenceType.Weekly, new DateOnly(2026, 12, 1), null, [DayOfWeek.Monday, DayOfWeek.Monday], null, new DateOnly(2026, 12, 1)));

        AssertInvalidRecurrence(exception);
    }

    [Fact]
    public void Create_RejectsUndefinedDaysOfWeek()
    {
        var exception = Assert.Throws<DomainException>(() =>
            RecurrenceRule.Create(
                RecurrenceType.Weekly,
                new DateOnly(2026, 12, 1),
                null,
                [(DayOfWeek)99],
                null,
                new DateOnly(2026, 12, 1)));

        AssertInvalidRecurrence(exception);
    }

    [Fact]
    public void Create_RejectsDayOfWeekForDaily()
    {
        var exception = Assert.Throws<DomainException>(() =>
            RecurrenceRule.Create(RecurrenceType.Daily, new DateOnly(2026, 12, 1), null, [DayOfWeek.Monday], null, new DateOnly(2026, 12, 1)));

        AssertInvalidRecurrence(exception);
    }

    [Fact]
    public void Create_RejectsMonthlyWithoutDay()
    {
        var exception = Assert.Throws<DomainException>(() =>
            RecurrenceRule.Create(RecurrenceType.Monthly, new DateOnly(2026, 12, 1), null, null, null, new DateOnly(2026, 12, 1)));

        AssertInvalidRecurrence(exception);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(32)]
    public void Create_RejectsMonthlyDayOutsideCalendarRange(int dayOfMonth)
    {
        var exception = Assert.Throws<DomainException>(() =>
            RecurrenceRule.Create(RecurrenceType.Monthly, new DateOnly(2026, 12, 1), null, null, dayOfMonth, new DateOnly(2026, 12, 1)));

        AssertInvalidRecurrence(exception);
    }

    [Fact]
    public void Create_EqualityUsesNormalizedValues()
    {
        var first = RecurrenceRule.Create(RecurrenceType.Weekly, new DateOnly(2026, 12, 1), null, [DayOfWeek.Friday, DayOfWeek.Monday], null, new DateOnly(2026, 12, 1));
        var second = RecurrenceRule.Create(RecurrenceType.Weekly, new DateOnly(2026, 12, 1), null, [DayOfWeek.Monday, DayOfWeek.Friday], null, new DateOnly(2026, 12, 1));

        Assert.Equal(first, second);
    }

    private static void AssertInvalidRecurrence(DomainException exception)
    {
        Assert.Equal("invalid_recurrence", exception.Code);
    }

    public static IEnumerable<object?[]> NoneAdditionalParameters =>
    [
        [new DateOnly(2026, 12, 2), null, null],
        [null, new[] { DayOfWeek.Monday }, null],
        [null, null, 1]
    ];
}
