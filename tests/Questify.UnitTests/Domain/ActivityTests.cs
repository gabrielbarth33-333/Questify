using Questify.Domain.Entities;
using Questify.Domain.Exceptions;
using Questify.Domain.ValueObjects;
using Xunit;

namespace Questify.UnitTests.Domain;

public sealed class ActivityTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 1, 21, 0, 0, TimeSpan.FromHours(-3));

    [Fact]
    public void Create_NormalizesTextAndStartsActive()
    {
        var activity = Activity.Create(ActivityDraftFactory.Create(
            title: "  Estudar C#  ",
            description: "  Uma hora  ",
            category: ActivityCategory.Studies,
            recurrence: CreateDailyRule()), FixedNow);

        Assert.Equal("Estudar C#", activity.Title);
        Assert.Equal("Uma hora", activity.Description);
        Assert.Equal(ActivityStatus.Active, activity.Status);
        Assert.Null(activity.ArchivedAt);
        Assert.Equal(activity.OwnerUserId, activity.CreatedByUserId);
        Assert.Equal(FixedNow.UtcDateTime, activity.CreatedAt);
        Assert.Equal(FixedNow.UtcDateTime, activity.UpdatedAt);
    }

    [Fact]
    public void Create_RejectsEmptyOwnerAndCreator()
    {
        Assert.Throws<ArgumentException>(() => Activity.Create(ActivityDraftFactory.Create(ownerUserId: Guid.Empty), FixedNow));
        Assert.Throws<ArgumentException>(() => Activity.Create(ActivityDraftFactory.Create(createdByUserId: Guid.Empty), FixedNow));
    }

    [Fact]
    public void Create_RejectsDifferentOwnerAndCreator()
    {
        var exception = Assert.Throws<DomainException>(() => Activity.Create(
            ActivityDraftFactory.Create(
                ownerUserId: Guid.NewGuid(),
                createdByUserId: Guid.NewGuid()),
            FixedNow));

        Assert.Equal("activity_identity_mismatch", exception.Code);
    }

    [Fact]
    public void Create_GroupActivity_AllowsGroupScopeWithoutPersonalOwner()
    {
        var groupId = Guid.NewGuid();
        var createdByUserId = Guid.NewGuid();
        var draft = ActivityDraftFactory.CreateGroup(groupId, createdByUserId);

        var activity = Activity.Create(draft, FixedNow);

        Assert.Null(activity.OwnerUserId);
        Assert.Equal(groupId, activity.GroupId);
        Assert.Equal(createdByUserId, activity.CreatedByUserId);
    }

    [Fact]
    public void Create_RejectsDraftWithNeitherOwnerNorGroup()
    {
        var draft = new ActivityDraft(
            new ActivityIdentity(null, Guid.NewGuid()),
            new ActivityDetails("Estudar", "Descrição", ActivityCategory.Studies, Weight.Create(3), Difficulty.Create(3)),
            new ActivitySchedule(60, 50, CreateDailyRule()));

        Assert.Throws<ArgumentException>(() => Activity.Create(draft, FixedNow));
    }

    [Fact]
    public void Create_RejectsDraftWithOwnerAndGroup()
    {
        var draft = new ActivityDraft(
            new ActivityIdentity(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()),
            new ActivityDetails("Estudar", "Descrição", ActivityCategory.Studies, Weight.Create(3), Difficulty.Create(3)),
            new ActivitySchedule(60, 50, CreateDailyRule()));

        Assert.Throws<DomainException>(() => Activity.Create(draft, FixedNow));
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public void Create_RejectsTitleOutsideRange(string title)
    {
        Assert.Throws<ArgumentException>(() => Activity.Create(ActivityDraftFactory.Create(title: title), FixedNow));
    }

    [Fact]
    public void Create_AcceptsTitleAndDescriptionAtMaximumAndMinimumBoundaries()
    {
        var minimum = Activity.Create(
            ActivityDraftFactory.Create(title: "abc", description: new string('a', 1000)),
            FixedNow);
        var maximum = Activity.Create(
            ActivityDraftFactory.Create(title: new string('b', 100), description: null),
            FixedNow);

        Assert.Equal("abc", minimum.Title);
        Assert.Equal(1000, minimum.Description!.Length);
        Assert.Equal(100, maximum.Title.Length);
        Assert.Null(maximum.Description);
    }

    [Fact]
    public void Create_RejectsDescriptionOverMaximum()
    {
        Assert.Throws<ArgumentException>(() => Activity.Create(
            ActivityDraftFactory.Create(description: new string('a', 1001)), FixedNow));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1441)]
    public void Create_RejectsInvalidDuration(int duration)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Activity.Create(
            ActivityDraftFactory.Create(estimatedDurationMinutes: duration), FixedNow));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1440)]
    public void Create_AcceptsDurationBoundaries(int duration)
    {
        var activity = Activity.Create(
            ActivityDraftFactory.Create(estimatedDurationMinutes: duration),
            FixedNow);

        Assert.Equal(duration, activity.EstimatedDurationMinutes);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void Create_RejectsInvalidXp(int xp)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Activity.Create(
            ActivityDraftFactory.Create(xpReward: xp), FixedNow));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(100)]
    public void Create_AcceptsXpBoundaries(int xp)
    {
        var activity = Activity.Create(ActivityDraftFactory.Create(xpReward: xp), FixedNow);

        Assert.Equal(xp, activity.XpReward);
    }

    [Fact]
    public void Update_UpdatesEditableFieldsAndPreservesIdentity()
    {
        var activity = Activity.Create(ActivityDraftFactory.Create(), FixedNow);
        var id = activity.Id;
        var ownerUserId = activity.OwnerUserId;
        var createdByUserId = activity.CreatedByUserId;
        var createdAt = activity.CreatedAt;
        var later = FixedNow.AddHours(2);
        var draft = ActivityDraftFactory.Create(
            title: "  Novo título  ",
            description: "  Nova descrição  ",
            category: ActivityCategory.Health,
            weight: Weight.Create(5),
            difficulty: Difficulty.Create(1),
            estimatedDurationMinutes: null,
            xpReward: 90);

        activity.Update(draft, later);

        Assert.Equal(id, activity.Id);
        Assert.Equal(ownerUserId, activity.OwnerUserId);
        Assert.Equal(createdByUserId, activity.CreatedByUserId);
        Assert.Equal(createdAt, activity.CreatedAt);
        Assert.Equal("Novo título", activity.Title);
        Assert.Equal("Nova descrição", activity.Description);
        Assert.Equal(ActivityCategory.Health, activity.Category);
        Assert.Equal(5, activity.Weight.Value);
        Assert.Equal(1, activity.Difficulty.Value);
        Assert.Null(activity.EstimatedDurationMinutes);
        Assert.Equal(90, activity.XpReward);
        Assert.Equal(later.UtcDateTime, activity.UpdatedAt);
    }

    [Fact]
    public void Update_ArchivedActivityThrowsStableDomainError()
    {
        var activity = Activity.Create(ActivityDraftFactory.Create(), FixedNow);
        activity.Archive(FixedNow.AddHours(1));

        var exception = Assert.Throws<DomainException>(() =>
            activity.Update(ActivityDraftFactory.Create(title: "Outro título"), FixedNow.AddHours(2)));

        Assert.Equal("activity_archived", exception.Code);
    }

    [Fact]
    public void Archive_IsIdempotentAndDoesNotReactivate()
    {
        var archivedAt = FixedNow.AddHours(1);
        var activity = Activity.Create(ActivityDraftFactory.Create(), FixedNow);

        activity.Archive(archivedAt);
        activity.Archive(archivedAt.AddHours(1));

        Assert.Equal(ActivityStatus.Archived, activity.Status);
        Assert.Equal(archivedAt.UtcDateTime, activity.ArchivedAt);
        Assert.Equal(archivedAt.UtcDateTime, activity.UpdatedAt);
    }

    private static RecurrenceRule CreateDailyRule() =>
        RecurrenceRule.Create(RecurrenceType.Daily, DateOnly.FromDateTime(FixedNow.Date), null, null, null,
            DateOnly.FromDateTime(FixedNow.Date));

    private static class ActivityDraftFactory
    {
        public static ActivityDraft CreateGroup(Guid groupId, Guid createdByUserId) =>
            new(
                new ActivityIdentity(null, createdByUserId, groupId),
                new ActivityDetails(
                    "Estudar",
                    "Descrição",
                    ActivityCategory.Studies,
                    Weight.Create(3),
                    Difficulty.Create(3)),
                new ActivitySchedule(60, 50, CreateDailyRule()));

        public static ActivityDraft Create(
            Guid? ownerUserId = null,
            Guid? createdByUserId = null,
            string title = "Estudar",
            string? description = "Descrição",
            ActivityCategory? category = null,
            Weight? weight = null,
            Difficulty? difficulty = null,
            int? estimatedDurationMinutes = 60,
            int xpReward = 50,
            RecurrenceRule? recurrence = null) =>
            new(
                new ActivityIdentity(
                    ownerUserId ??= Guid.NewGuid(),
                    createdByUserId ?? ownerUserId.Value),
                new ActivityDetails(
                    title,
                    description,
                    category ?? ActivityCategory.Studies,
                    weight ?? Weight.Create(3),
                    difficulty ?? Difficulty.Create(3)),
                new ActivitySchedule(
                    estimatedDurationMinutes,
                    xpReward,
                    recurrence ?? CreateDailyRule()));
    }
}
