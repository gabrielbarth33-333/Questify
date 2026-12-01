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

public sealed record UserProgressResponse
{
    public UserProgressResponse()
    {
    }

    public long TotalXp { get; init; }
    public int Level { get; init; }
    public long XpIntoLevel { get; init; }
    public long? XpForNextLevel { get; init; }
    public decimal? ProgressPercent { get; init; }
    public int CurrentStreak { get; init; }
    public int LongestStreak { get; init; }
}
