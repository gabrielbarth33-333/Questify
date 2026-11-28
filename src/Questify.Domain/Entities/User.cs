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

    private static void ValidateRequired(string value, string paramName, string message)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException(message, paramName);
        }
    }
}
