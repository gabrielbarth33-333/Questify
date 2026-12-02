using System.Collections.Immutable;
using Questify.Domain.Services;
using Xunit;

namespace Questify.UnitTests.Domain;

public sealed class RecurrenceBitmaskConverterTests
{
    [Theory]
    [InlineData(DayOfWeek.Monday, 1)]
    [InlineData(DayOfWeek.Tuesday, 2)]
    [InlineData(DayOfWeek.Sunday, 64)]
    public void ToBitmask_UsesDocumentedBits(DayOfWeek day, short bit)
    {
        Assert.Equal(bit, RecurrenceBitmaskConverter.ToBitmask([day]));
    }

    [Fact]
    public void ToBitmask_CombinesDays()
    {
        Assert.Equal(
            1 + 4 + 32 + 64,
            RecurrenceBitmaskConverter.ToBitmask(
                [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Saturday, DayOfWeek.Sunday]));
    }

    [Fact]
    public void FromBitmask_ZeroReturnsEmptyAndValidMasksRoundTrip()
    {
        Assert.Empty(RecurrenceBitmaskConverter.FromBitmask(0));

        var days = ImmutableArray.Create(
            DayOfWeek.Monday,
            DayOfWeek.Wednesday,
            DayOfWeek.Sunday);

        Assert.True(days.SequenceEqual(RecurrenceBitmaskConverter.FromBitmask(
            RecurrenceBitmaskConverter.ToBitmask(days))));
    }

    [Theory]
    [MemberData(nameof(AllValidMasks))]
    public void AllValidMasks_ConvertToExpectedDaysAndRoundTrip(
        short mask,
        DayOfWeek[] expectedDays)
    {
        var actualDays = RecurrenceBitmaskConverter.FromBitmask(mask);

        Assert.Equal(expectedDays, actualDays);
        Assert.Equal(mask, RecurrenceBitmaskConverter.ToBitmask(actualDays));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(128)]
    [InlineData(255)]
    public void FromBitmask_RejectsBitsOutsidePostgresDayMask(short mask)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => RecurrenceBitmaskConverter.FromBitmask(mask));
    }

    [Fact]
    public void ToBitmask_RejectsUndefinedDays()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => RecurrenceBitmaskConverter.ToBitmask([(DayOfWeek)7]));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => RecurrenceBitmaskConverter.ToBitmask([(DayOfWeek)(-1)]));
    }

    public static IEnumerable<object[]> AllValidMasks =>
        Enumerable.Range(0, 128)
            .Select(mask =>
                new object[]
                {
                    (short)mask,
                    new[]
                    {
                        (mask & 1) != 0 ? DayOfWeek.Monday : (DayOfWeek?)null,
                        (mask & 2) != 0 ? DayOfWeek.Tuesday : null,
                        (mask & 4) != 0 ? DayOfWeek.Wednesday : null,
                        (mask & 8) != 0 ? DayOfWeek.Thursday : null,
                        (mask & 16) != 0 ? DayOfWeek.Friday : null,
                        (mask & 32) != 0 ? DayOfWeek.Saturday : null,
                        (mask & 64) != 0 ? DayOfWeek.Sunday : null
                    }
                        .Where(day => day.HasValue)
                        .Select(day => day!.Value)
                        .ToArray()
                });
}
