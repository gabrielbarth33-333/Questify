using System.Diagnostics.CodeAnalysis;
using Questify.Domain.Exceptions;

namespace Questify.Domain.Entities;

public sealed class Group
{
    private Group()
    {
        Name = string.Empty;
        TimeZoneId = string.Empty;
        CreatedAt = DateTime.UnixEpoch;
        UpdatedAt = DateTime.UnixEpoch;
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; }

    public string? Description { get; private set; }

    public string TimeZoneId { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public DateTime? ArchivedAt { get; private set; }

    [SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters", Justification = "Factory signature is defined by the phase-6 domain contract.")]
    public static Group Create(
        string name,
        string? description,
        string timeZoneId,
        DateTimeOffset now)
    {
        ValidateName(name);
        ValidateDescription(description);
        ValidateTimeZoneId(timeZoneId);

        var utcNow = now.UtcDateTime;
        return new Group
        {
            Id = Guid.NewGuid(),
            Name = name.Trim(),
            Description = NormalizeDescription(description),
            TimeZoneId = timeZoneId.Trim(),
            CreatedAt = utcNow,
            UpdatedAt = utcNow
        };
    }

    [SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters", Justification = "Update signature is defined by the phase-6 domain contract.")]
    public void Update(
        string name,
        string? description,
        string timeZoneId,
        DateTimeOffset now)
    {
        if (ArchivedAt.HasValue)
        {
            throw new DomainException("group_archived", "Grupos arquivados não podem ser atualizados.");
        }

        ValidateName(name);
        ValidateDescription(description);
        ValidateTimeZoneId(timeZoneId);

        Name = name.Trim();
        Description = NormalizeDescription(description);
        TimeZoneId = timeZoneId.Trim();
        UpdatedAt = now.UtcDateTime;
    }

    public void Archive(DateTimeOffset now)
    {
        if (ArchivedAt.HasValue)
        {
            return;
        }

        var utcNow = now.UtcDateTime;
        ArchivedAt = utcNow;
        UpdatedAt = utcNow;
    }

    private static void ValidateName(string name)
    {
        var normalized = name?.Trim() ?? string.Empty;
        if (normalized.Length is < 3 or > 60)
        {
            throw new ArgumentException("O nome deve ter entre 3 e 60 caracteres.", nameof(name));
        }
    }

    private static void ValidateDescription(string? description)
    {
        if (description?.Trim().Length > 500)
        {
            throw new ArgumentException("A descrição deve ter no máximo 500 caracteres.", nameof(description));
        }
    }

    private static string? NormalizeDescription(string? description)
    {
        var normalized = description?.Trim();
        return string.IsNullOrEmpty(normalized) ? null : normalized;
    }

    private static void ValidateTimeZoneId(string timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId) || TryGetTimeZoneInfo(timeZoneId.Trim()) is null)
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

    private static TimeZoneInfo? TryGetConvertedTimeZoneInfo(string timeZoneId)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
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

    [SuppressMessage("Globalization", "CA1416:Validate platform compatibility", Justification = "Time zone conversion is supported by the target framework.")]
    private static bool TryConvertToWindowsId(string timeZoneId, [NotNullWhen(true)] out string? windowsId) =>
        TimeZoneInfo.TryConvertIanaIdToWindowsId(timeZoneId, out windowsId);

    [SuppressMessage("Globalization", "CA1416:Validate platform compatibility", Justification = "Time zone conversion is supported by the target framework.")]
    private static bool TryConvertToIanaId(string timeZoneId, [NotNullWhen(true)] out string? ianaId) =>
        TimeZoneInfo.TryConvertWindowsIdToIanaId(timeZoneId, out ianaId);
}
