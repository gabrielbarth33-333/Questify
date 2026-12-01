namespace Questify.Application.DTOs;

public sealed record UpdateUserProfileCommand(
    string DisplayName,
    string TimeZoneId);

public sealed record UserProfileResponse(
    Guid Id,
    string Email,
    string Username,
    string DisplayName,
    string TimeZoneId);

public sealed record UserProgressResponse(
    long TotalXp,
    int Level,
    long XpIntoLevel,
    long? XpForNextLevel,
    decimal? ProgressPercent,
    int CurrentStreak,
    int LongestStreak);
