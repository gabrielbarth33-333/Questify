namespace Questify.Application.Options;

public sealed class GroupLimitsOptions
{
    public const int DefaultMaxGroupsPerUser = 10;

    public int MaxGroupsPerUser { get; set; } = DefaultMaxGroupsPerUser;

    public void Validate()
    {
        if (MaxGroupsPerUser < 1)
        {
            throw new InvalidOperationException("Limits:MaxGroupsPerUser must be at least 1.");
        }
    }
}
