using Questify.Application.Exceptions;

namespace Questify.Application.Validators;

public static class GroupRequestValidator
{
    public static void ValidateGroup(string? name, string? description, string? timeZoneId)
    {
        var normalizedName = name?.Trim() ?? string.Empty;
        if (normalizedName.Length is < 3 or > 60)
        {
            throw new ValidationException(
                "validation_error",
                "O nome deve ter entre 3 e 60 caracteres.");
        }

        if (description?.Trim().Length > 500)
        {
            throw new ValidationException(
                "validation_error",
                "A descrição deve ter no máximo 500 caracteres.");
        }

        if (!IsValidGroupTimeZone(timeZoneId))
        {
            throw new ValidationException("validation_error", "Time zone inválido.");
        }
    }

    public static string NormalizeUsernameOrEmail(string? usernameOrEmail)
    {
        var normalized = usernameOrEmail?.Trim() ?? string.Empty;
        if (normalized.Length == 0)
        {
            throw new ValidationException(
                "validation_error",
                "Username ou e-mail é obrigatório.");
        }

        return normalized;
    }

    private static bool IsValidGroupTimeZone(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return false;
        }

        var normalized = timeZoneId.Trim();
        try
        {
            _ = TimeZoneInfo.FindSystemTimeZoneById(normalized);
            return true;
        }
        catch (TimeZoneNotFoundException)
        {
        }
        catch (InvalidTimeZoneException)
        {
        }

        return HasIanaMapping(normalized) || HasWindowsMapping(normalized);
    }

    private static bool HasIanaMapping(string timeZoneId)
    {
        try
        {
            return TimeZoneInfo.TryConvertWindowsIdToIanaId(timeZoneId, out var ianaId)
                && !string.IsNullOrWhiteSpace(ianaId);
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
}
