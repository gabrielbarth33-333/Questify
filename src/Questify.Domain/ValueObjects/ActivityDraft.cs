using System.Diagnostics.CodeAnalysis;

namespace Questify.Domain.ValueObjects;

public sealed record ActivityIdentity(Guid? OwnerUserId, Guid CreatedByUserId, Guid? GroupId = null);

public sealed record ActivityDetails(
    string Title,
    string? Description,
    ActivityCategory Category,
    Weight Weight,
    Difficulty Difficulty);

public sealed record ActivitySchedule(
    int? EstimatedDurationMinutes,
    int XpReward,
    RecurrenceRule RecurrenceRule);

public sealed class ActivityDraft
{
    public ActivityDraft(ActivityIdentity identity, ActivityDetails details, ActivitySchedule schedule)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(schedule);
        Identity = identity;
        Details = details;
        Schedule = schedule;
    }

    public ActivityIdentity Identity { get; }

    public ActivityDetails Details { get; }

    public ActivitySchedule Schedule { get; }

    public static ActivityDraft ForPersonal(
        Guid ownerUserId,
        ActivityDetails details,
        ActivitySchedule schedule) =>
        new(new ActivityIdentity(ownerUserId, ownerUserId), details, schedule);

    [SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
        Justification = "The group activity factory exposes the complete identity and content contract.")]
    public static ActivityDraft ForGroup(
        Guid groupId,
        Guid createdByUserId,
        ActivityDetails details,
        ActivitySchedule schedule) =>
        new(new ActivityIdentity(null, createdByUserId, groupId), details, schedule);

    public Guid? OwnerUserId => Identity.OwnerUserId;

    public Guid CreatedByUserId => Identity.CreatedByUserId;

    public Guid? GroupId => Identity.GroupId;

    public string Title => Details.Title;

    public string? Description => Details.Description;

    public ActivityCategory Category => Details.Category;

    public Weight Weight => Details.Weight;

    public Difficulty Difficulty => Details.Difficulty;

    public int? EstimatedDurationMinutes => Schedule.EstimatedDurationMinutes;

    public int XpReward => Schedule.XpReward;

    public RecurrenceRule RecurrenceRule => Schedule.RecurrenceRule;
}
