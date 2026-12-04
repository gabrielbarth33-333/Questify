namespace Questify.Application.Options;

public sealed class GroupLimitsOptions
{
    public const int DefaultMaxMembersPerGroup = 30;
    public const int DefaultMaxGroupsPerUser = 10;
    public const int DefaultMaxActiveActivitiesPerGroup = 50;

    public int MaxMembersPerGroup { get; set; } = DefaultMaxMembersPerGroup;

    public int MaxGroupsPerUser { get; set; } = DefaultMaxGroupsPerUser;

    public int MaxActiveActivitiesPerGroup { get; set; } = DefaultMaxActiveActivitiesPerGroup;

    public void Validate()
    {
        if (MaxMembersPerGroup < 1)
        {
            throw new InvalidOperationException("Limits:MaxMembersPerGroup must be at least 1.");
        }

        if (MaxGroupsPerUser < 1)
        {
            throw new InvalidOperationException("Limits:MaxGroupsPerUser must be at least 1.");
        }

        if (MaxActiveActivitiesPerGroup < 1)
        {
            throw new InvalidOperationException(
                "Limits:MaxActiveActivitiesPerGroup must be at least 1.");
        }
    }
}
