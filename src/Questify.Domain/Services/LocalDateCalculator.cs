using System.Diagnostics.CodeAnalysis;

namespace Questify.Domain.Services;

public static class LocalDateCalculator
{
    public static DateOnly GetDate(TimeProvider timeProvider, string timeZoneId)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        return GetDate(timeProvider.GetUtcNow(), timeZoneId);
    }

    public static DateOnly GetDate(DateTimeOffset utcNow, string timeZoneId)
    {

        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            throw new ArgumentException("Time zone is required.", nameof(timeZoneId));
        }

        var normalizedTimeZoneId = timeZoneId.Trim();
        var timeZone = ResolveTimeZone(normalizedTimeZoneId);
        var localNow = TimeZoneInfo.ConvertTime(utcNow, timeZone);

        return DateOnly.FromDateTime(localNow.DateTime);
    }

    private static TimeZoneInfo ResolveTimeZone(string timeZoneId)
    {
        if (TryFindTimeZone(timeZoneId, out var timeZone))
        {
            return timeZone;
        }

        if (TryConvertIanaToWindows(timeZoneId, out var windowsId)
            && TryFindTimeZone(windowsId, out timeZone))
        {
            return timeZone;
        }

        if (TryConvertWindowsToIana(timeZoneId, out var ianaId)
            && TryFindTimeZone(ianaId, out timeZone))
        {
            return timeZone;
        }

        throw new ArgumentException(
            $"Time zone '{timeZoneId}' is invalid.",
            nameof(timeZoneId));
    }

    private static bool TryFindTimeZone(
        string timeZoneId,
        [NotNullWhen(true)] out TimeZoneInfo? timeZone)
    {
        try
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            return true;
        }
        catch (TimeZoneNotFoundException)
        {
            timeZone = null;
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            timeZone = null;
            return false;
        }
    }

    private static bool TryConvertIanaToWindows(
        string timeZoneId,
        [NotNullWhen(true)] out string? windowsId)
    {
#pragma warning disable CA1416
        return TimeZoneInfo.TryConvertIanaIdToWindowsId(timeZoneId, out windowsId);
#pragma warning restore CA1416
    }

    private static bool TryConvertWindowsToIana(
        string timeZoneId,
        [NotNullWhen(true)] out string? ianaId)
    {
#pragma warning disable CA1416
        return TimeZoneInfo.TryConvertWindowsIdToIanaId(timeZoneId, out ianaId);
#pragma warning restore CA1416
    }
}
