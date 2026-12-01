using System.Diagnostics.CodeAnalysis;

namespace Questify.Application.Validators;

public static class TimeZoneIdValidator
{
    public static bool IsValid(string timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return false;
        }

        return HasWindowsMapping(timeZoneId) || IsKnownIanaId(timeZoneId);
    }

    [SuppressMessage("Reliability", "CA1416:Validate platform compatibility", Justification = "TryConvertIanaIdToWindowsId is used only for validation fallback.")]
    private static bool HasWindowsMapping(string timeZoneId)
    {
        try
        {
            return TimeZoneInfo.TryConvertIanaIdToWindowsId(timeZoneId, out var windowsId)
                && !string.IsNullOrWhiteSpace(windowsId);
        }
        catch (TimeZoneNotFoundException)
        {
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            return false;
        }
    }

    private static bool IsKnownIanaId(string timeZoneId)
    {
        try
        {
            _ = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            return timeZoneId.Contains('/', StringComparison.Ordinal);
        }
        catch (TimeZoneNotFoundException)
        {
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            return false;
        }
    }
}
