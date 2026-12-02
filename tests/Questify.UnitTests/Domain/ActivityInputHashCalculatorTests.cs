using Questify.Domain.Services;
using Questify.Domain.ValueObjects;
using Xunit;

namespace Questify.UnitTests.Domain;

public sealed class ActivityInputHashCalculatorTests
{
    [Fact]
    public void Calculate_UsesNormalizedSevenLineInputAndLowercaseSha256()
    {
        var first = ActivityInputHashCalculator.Calculate(
            new ActivityInputHashData("  Título ", " Desc ", ActivityCategory.Studies, 60, 3, 4, "v1"));
        var second = ActivityInputHashCalculator.Calculate(
            new ActivityInputHashData("Título", "Desc", ActivityCategory.Studies, 60, 3, 4, "v1"));

        Assert.Equal(64, first.Length);
        Assert.Matches("^[0-9a-f]{64}$", first);
        Assert.Equal(first, second);
        Assert.Equal(
            "65cf923b064ee98cc3ffb1189e76a21cce930a9ef66d4b00b63a7060565ed34f",
            first);
    }

    [Theory]
    [MemberData(nameof(InputChanges))]
    public void Calculate_ChangesWhenAnyInputChanges(ActivityInputHashData changed)
    {
        var baseline = new ActivityInputHashData(
            "Título",
            "Desc",
            ActivityCategory.Studies,
            60,
            3,
            4,
            "v1");

        Assert.NotEqual(
            ActivityInputHashCalculator.Calculate(baseline),
            ActivityInputHashCalculator.Calculate(changed));
    }

    public static IEnumerable<object[]> InputChanges =>
    [
        [new ActivityInputHashData("Outro", "Desc", ActivityCategory.Studies, 60, 3, 4, "v1")],
        [new ActivityInputHashData("Título", "Outra", ActivityCategory.Studies, 60, 3, 4, "v1")],
        [new ActivityInputHashData("Título", "Desc", ActivityCategory.Health, 60, 3, 4, "v1")],
        [new ActivityInputHashData("Título", "Desc", ActivityCategory.Studies, 61, 3, 4, "v1")],
        [new ActivityInputHashData("Título", "Desc", ActivityCategory.Studies, 60, 2, 4, "v1")],
        [new ActivityInputHashData("Título", "Desc", ActivityCategory.Studies, 60, 3, 5, "v1")],
        [new ActivityInputHashData("Título", "Desc", ActivityCategory.Studies, 60, 3, 4, "v2")]
    ];

    [Fact]
    public void Calculate_UsesEmptyFieldsForNullDescriptionAndDuration()
    {
        var data = new ActivityInputHashData(
            "Título",
            null,
            ActivityCategory.Studies,
            null,
            3,
            4,
            "v1");

        Assert.Equal(
            ActivityInputHashCalculator.Calculate(data),
            ActivityInputHashCalculator.Calculate(
                new ActivityInputHashData("Título", string.Empty, ActivityCategory.Studies, null, 3, 4, "v1")));
    }

    [Fact]
    public void Calculate_ExcludesRecurrenceFromCanonicalInput()
    {
        var today = new DateOnly(2026, 12, 1);
        var daily = RecurrenceRule.Create(
            RecurrenceType.Daily,
            today,
            null,
            null,
            null,
            today);
        var weekly = RecurrenceRule.Create(
            RecurrenceType.Weekly,
            today,
            null,
            [DayOfWeek.Monday],
            null,
            today);

        var dailyDraft = CreateDraft(daily);
        var weeklyDraft = CreateDraft(weekly);

        Assert.NotEqual(dailyDraft.RecurrenceRule, weeklyDraft.RecurrenceRule);
        Assert.Equal(
            CalculateFor(dailyDraft),
            CalculateFor(weeklyDraft));

        static string CalculateFor(ActivityDraft draft)
        {
            return ActivityInputHashCalculator.Calculate(
                new ActivityInputHashData(
                    draft.Title,
                    draft.Description,
                    draft.Category,
                    draft.EstimatedDurationMinutes,
                    draft.Weight.Value,
                    draft.Difficulty.Value,
                    "v1"));
        }

        static ActivityDraft CreateDraft(RecurrenceRule recurrence) =>
            new(
                new ActivityIdentity(Guid.NewGuid(), Guid.NewGuid()),
                new ActivityDetails(
                    "Título",
                    "Desc",
                    ActivityCategory.Studies,
                    Weight.Create(3),
                    Difficulty.Create(4)),
                new ActivitySchedule(60, 50, recurrence));
    }
}
