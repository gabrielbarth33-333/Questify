using Questify.Domain.Services;
using Xunit;

namespace Questify.UnitTests.Domain;

public sealed class LocalDateCalculatorTests
{
    [Fact]
    public void GetDate_UsesSaoPauloTimezoneAcrossUtcDayBoundary()
    {
        var provider = new FakeTimeProvider(
            new DateTimeOffset(2026, 12, 1, 1, 0, 0, TimeSpan.Zero));

        var date = LocalDateCalculator.GetDate(provider, "America/Sao_Paulo");

        Assert.Equal(new DateOnly(2026, 11, 30), date);
    }

    [Fact]
    public void GetDate_UsesTokyoTimezoneWhenLocalDateIsAheadOfUtc()
    {
        var provider = new FakeTimeProvider(
            new DateTimeOffset(2026, 11, 30, 23, 0, 0, TimeSpan.Zero));

        var date = LocalDateCalculator.GetDate(provider, "Asia/Tokyo");

        Assert.Equal(new DateOnly(2026, 12, 1), date);
    }

    [Fact]
    public void GetDate_UsesAucklandTimezoneAcrossUtcDayBoundary()
    {
        var provider = new FakeTimeProvider(
            new DateTimeOffset(2026, 12, 1, 11, 0, 0, TimeSpan.Zero));

        var date = LocalDateCalculator.GetDate(provider, "Pacific/Auckland");

        Assert.Equal(new DateOnly(2026, 12, 2), date);
    }

    [Fact]
    public void GetDate_UsesDaylightSavingOffsetInNewYork()
    {
        var provider = new FakeTimeProvider(
            new DateTimeOffset(2026, 7, 1, 3, 0, 0, TimeSpan.Zero));

        var date = LocalDateCalculator.GetDate(provider, "America/New_York");

        Assert.Equal(new DateOnly(2026, 6, 30), date);
    }

    [Fact]
    public void GetDate_ResolvesWindowsTimezoneIdentifier()
    {
        var provider = new FakeTimeProvider(
            new DateTimeOffset(2026, 7, 1, 3, 0, 0, TimeSpan.Zero));

        var date = LocalDateCalculator.GetDate(provider, "Eastern Standard Time");

        Assert.Equal(new DateOnly(2026, 6, 30), date);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Invalid/TimeZone")]
    public void GetDate_RejectsMissingOrInvalidTimezone(string? timeZoneId)
    {
        var provider = new FakeTimeProvider(
            new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));

        Assert.Throws<ArgumentException>(
            () => LocalDateCalculator.GetDate(provider, timeZoneId!));
    }

    private sealed class FakeTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
