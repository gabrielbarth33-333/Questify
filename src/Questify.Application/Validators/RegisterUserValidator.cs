using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;

namespace Questify.Application.Validators;

public static partial class RegisterUserValidator
{
    private const string DefaultTimeZoneId = "America/Sao_Paulo";

    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "Identity values are normalized to lowercase by design.")]
    public static RegisterCommand ValidateAndNormalize(RegisterCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        var email = NormalizeIdentity(command.Email, "E-mail é obrigatório.");
        var username = NormalizeIdentity(command.Username, "Username é obrigatório.");
        var displayName = command.DisplayName?.Trim() ?? string.Empty;
        var password = command.Password ?? string.Empty;
        var timeZoneId = string.IsNullOrWhiteSpace(command.TimeZoneId)
            ? DefaultTimeZoneId
            : command.TimeZoneId.Trim();

        ValidateEmail(email);
        ValidateUsername(username);
        ValidateDisplayName(displayName);
        ValidatePassword(password);
        ValidateTimeZoneId(timeZoneId);

        return command with
        {
            Email = email,
            Username = username,
            DisplayName = displayName,
            Password = password,
            TimeZoneId = timeZoneId
        };
    }

    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "Identity values are normalized to lowercase by design.")]
    private static string NormalizeIdentity(string? value, string requiredMessage)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ValidationException("validation_error", requiredMessage);
        }

        return value.Trim().ToLowerInvariant();
    }

    private static void ValidateEmail(string email)
    {
        if (email.Length > 254 || !EmailRegex().IsMatch(email))
        {
            throw new ValidationException("validation_error", "E-mail inválido.");
        }
    }

    private static void ValidateUsername(string username)
    {
        if (!UsernameRegex().IsMatch(username))
        {
            throw new ValidationException("validation_error", "Username inválido.");
        }
    }

    private static void ValidateDisplayName(string displayName)
    {
        if (displayName.Length is < 2 or > 60)
        {
            throw new ValidationException("validation_error", "Nome de exibição deve ter entre 2 e 60 caracteres.");
        }
    }

    private static void ValidatePassword(string password)
    {
        if (password.Length is < 8 or > 128)
        {
            throw new ValidationException("validation_error", "Senha deve ter entre 8 e 128 caracteres.");
        }

        if (!password.Any(char.IsLower)
            || !password.Any(char.IsUpper)
            || !password.Any(char.IsDigit)
            || !password.Any(character => !char.IsLetterOrDigit(character)))
        {
            throw new ValidationException(
                "validation_error",
                "Senha deve conter letra maiúscula, minúscula, número e caractere especial.");
        }
    }

    private static void ValidateTimeZoneId(string timeZoneId)
    {
        if (!IsValidIanaTimeZone(timeZoneId))
        {
            throw new ValidationException("validation_error", "Time zone inválido.");
        }
    }

    private static bool IsValidIanaTimeZone(string timeZoneId)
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
            if (TimeZoneInfo.TryConvertIanaIdToWindowsId(timeZoneId, out var windowsId)
                && !string.IsNullOrWhiteSpace(windowsId))
            {
                return true;
            }
        }
        catch (InvalidTimeZoneException)
        {
            return false;
        }
        catch (TimeZoneNotFoundException)
        {
            return false;
        }

        return false;
    }

    private static bool IsKnownIanaId(string timeZoneId)
    {
        try
        {
            _ = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            return timeZoneId.Contains('/', StringComparison.Ordinal);
        }
        catch (InvalidTimeZoneException)
        {
            return false;
        }
        catch (TimeZoneNotFoundException)
        {
            return false;
        }
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex EmailRegex();

    [GeneratedRegex("^[a-z0-9_.]{3,30}$", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex UsernameRegex();
}
