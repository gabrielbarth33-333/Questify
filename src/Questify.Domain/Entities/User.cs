using System.Diagnostics.CodeAnalysis;

namespace Questify.Domain.Entities;

public sealed class User
{
    private User()
    {
        Id = Guid.Empty;
        Email = string.Empty;
        Username = string.Empty;
        DisplayName = string.Empty;
        PasswordHash = string.Empty;
        TimeZoneId = string.Empty;
        CreatedAt = DateTime.UnixEpoch;
        UpdatedAt = DateTime.UnixEpoch;
    }

    public Guid Id { get; private set; }

    public string Email { get; private set; }

    public string Username { get; private set; }

    public string DisplayName { get; private set; }

    public string PasswordHash { get; private set; }

    public string TimeZoneId { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    [SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters", Justification = "Factory signature is defined by the phase-1 contract.")]
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "Identity values are normalized to lowercase by design.")]
    public static User Create(
        string email,
        string username,
        string displayName,
        string passwordHash,
        string timeZoneId,
        DateTimeOffset now)
    {
        ValidateRequired(email, nameof(email), "Email is required.");
        ValidateRequired(username, nameof(username), "Username is required.");
        ValidateRequired(displayName, nameof(displayName), "Display name is required.");
        ValidateRequired(passwordHash, nameof(passwordHash), "Password hash is required.");
        ValidateRequired(timeZoneId, nameof(timeZoneId), "Time zone is required.");
        ValidateEmailFormat(email);
        ValidateUsernameFormat(username);
        ValidateTimeZoneId(timeZoneId);

        var utcNow = now.UtcDateTime;

        return new User
        {
            Id = Guid.NewGuid(),
            Email = email.Trim().ToLowerInvariant(),
            Username = username.Trim().ToLowerInvariant(),
            DisplayName = displayName.Trim(),
            PasswordHash = passwordHash,
            TimeZoneId = timeZoneId.Trim(),
            CreatedAt = utcNow,
            UpdatedAt = utcNow
        };
    }

    public void UpdateProfile(
        string displayName,
        string timeZoneId,
        DateTimeOffset now)
    {
        ValidateRequired(displayName, nameof(displayName), "Display name is required.");
        ValidateRequired(timeZoneId, nameof(timeZoneId), "Time zone is required.");

        var normalizedDisplayName = displayName.Trim();
        if (normalizedDisplayName.Length is < 2 or > 60)
        {
            throw new ArgumentException("Display name format is invalid.", nameof(displayName));
        }

        ValidateTimeZoneId(timeZoneId);

        DisplayName = normalizedDisplayName;
        TimeZoneId = timeZoneId.Trim();
        UpdatedAt = now.UtcDateTime;
    }

    private static void ValidateRequired(string value, string paramName, string message)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException(message, paramName);
        }
    }

    [SuppressMessage("Globalization", "CA1307:Specify StringComparison", Justification = "Character-based lookups are ordinal by definition.")]
    private static void ValidateEmailFormat(string email)
    {
        var normalized = email.Trim();
        var atIndex = normalized.IndexOf('@');

        if (atIndex <= 0 || atIndex != normalized.LastIndexOf('@') || atIndex == normalized.Length - 1)
        {
            throw new ArgumentException("Email format is invalid.", nameof(email));
        }

        if (normalized.Contains(' ', StringComparison.Ordinal))
        {
            throw new ArgumentException("Email format is invalid.", nameof(email));
        }

        var dotIndex = normalized.IndexOf('.', atIndex + 1);
        if (dotIndex <= atIndex + 1 || dotIndex == normalized.Length - 1)
        {
            throw new ArgumentException("Email format is invalid.", nameof(email));
        }
    }

    private static void ValidateUsernameFormat(string username)
    {
        var normalized = username.Trim();

        if (normalized.Length is < 3 or > 30)
        {
            throw new ArgumentException("Username format is invalid.", nameof(username));
        }

        foreach (var character in normalized)
        {
            if (char.IsLetterOrDigit(character))
            {
                continue;
            }

            if (character is '.' or '_')
            {
                continue;
            }

            throw new ArgumentException("Username format is invalid.", nameof(username));
        }
    }

    private static void ValidateTimeZoneId(string timeZoneId)
    {
        if (TryGetTimeZoneInfo(timeZoneId.Trim()) is null)
        {
            throw new ArgumentException("Time zone id is invalid.", nameof(timeZoneId));
        }
    }

    private static TimeZoneInfo? TryGetTimeZoneInfo(string timeZoneId)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
        }
        catch (InvalidTimeZoneException)
        {
        }

        if (TryConvertToWindowsId(timeZoneId, out var windowsId))
        {
            return TryGetConvertedTimeZoneInfo(windowsId);
        }

        if (TryConvertToIanaId(timeZoneId, out var ianaId))
        {
            return TryGetConvertedTimeZoneInfo(ianaId);
        }

        return null;
    }

    private static TimeZoneInfo? TryGetConvertedTimeZoneInfo(string convertedTimeZoneId)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(convertedTimeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            return null;
        }
        catch (InvalidTimeZoneException)
        {
            return null;
        }
    }

    private static bool TryConvertToWindowsId(string timeZoneId, [NotNullWhen(true)] out string? windowsId)
    {
#pragma warning disable CA1416
        return TimeZoneInfo.TryConvertIanaIdToWindowsId(timeZoneId, out windowsId);
#pragma warning restore CA1416
    }

    private static bool TryConvertToIanaId(string timeZoneId, [NotNullWhen(true)] out string? ianaId)
    {
#pragma warning disable CA1416
        return TimeZoneInfo.TryConvertWindowsIdToIanaId(timeZoneId, out ianaId);
#pragma warning restore CA1416
    }
}
