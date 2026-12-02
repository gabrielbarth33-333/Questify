using Questify.Domain.Entities;
using Questify.Domain.Exceptions;
using Questify.Domain.Services;
using Questify.Domain.ValueObjects;
using Xunit;

namespace Questify.UnitTests.Domain;

public sealed class OccurrenceResolverTests
{
    [Theory]
    [InlineData(RecurrenceType.Daily)]
    [InlineData(RecurrenceType.Weekly)]
    [InlineData(RecurrenceType.Monthly)]
    public void ResolveForCompletion_RequiresTodayToBeAnOccurrence(RecurrenceType type)
    {
        var activity = ActivityFixtures.Create(
            type,
            new DateOnly(2026, 12, 2),
            type == RecurrenceType.Daily ? new DateOnly(2026, 12, 2) : null);
        var invalidDate = new DateOnly(2026, 12, 3);

        var exception = Assert.Throws<DomainException>(() =>
            OccurrenceResolver.ResolveForCompletion(activity, invalidDate));

        Assert.Equal("occurrence_not_available", exception.Code);
        Assert.Equal("A ocorrência não está disponível nesta data.", exception.Message);
    }

    [Fact]
    public void ResolveForCompletion_AllowsUniqueActivityAfterStartDate()
    {
        var activity = ActivityFixtures.Create(RecurrenceType.None, new DateOnly(2026, 12, 2));

        var occurrence = OccurrenceResolver.ResolveForCompletion(
            activity,
            new DateOnly(2026, 12, 5));

        Assert.Equal(new DateOnly(2026, 12, 2), occurrence);
    }

    [Fact]
    public void ResolveForCompletion_RejectsDateBeforeStartDate()
    {
        var activity = ActivityFixtures.Create(RecurrenceType.Daily, new DateOnly(2026, 12, 2));

        Assert.Throws<DomainException>(() =>
            OccurrenceResolver.ResolveForCompletion(activity, new DateOnly(2026, 12, 1)));
    }

    [Theory]
    [InlineData(RecurrenceType.None)]
    [InlineData(RecurrenceType.Daily)]
    [InlineData(RecurrenceType.Weekly)]
    [InlineData(RecurrenceType.Monthly)]
    public void GetOccurrences_ReturnsOccurrencesForInclusiveInterval(RecurrenceType type)
    {
        var activity = ActivityFixtures.Create(type, new DateOnly(2026, 12, 2));

        var occurrences = OccurrenceResolver.GetOccurrences(
            activity,
            new DateOnly(2026, 12, 1),
            new DateOnly(2026, 12, 4));

        Assert.Equal(
            type switch
            {
                RecurrenceType.None => [new DateOnly(2026, 12, 2)],
                RecurrenceType.Daily =>
                    [new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 4)],
                RecurrenceType.Weekly => [new DateOnly(2026, 12, 2)],
                RecurrenceType.Monthly => [new DateOnly(2026, 12, 2)],
                _ => throw new ArgumentOutOfRangeException(nameof(type))
            },
            occurrences);
    }

    [Fact]
    public void GetOccurrences_RejectsIntervalsOutsideResolverLimit()
    {
        var activity = ActivityFixtures.Create(RecurrenceType.Daily, new DateOnly(2026, 12, 2));

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            OccurrenceResolver.GetOccurrences(
                activity,
                new DateOnly(2026, 12, 1),
                new DateOnly(2027, 1, 2)));
    }

    private static class ActivityFixtures
    {
        public static Activity Create(RecurrenceType type, DateOnly startDate, DateOnly? endDate = null)
        {
            var recurrenceRule = RecurrenceRule.Create(
                type,
                startDate,
                endDate,
                type == RecurrenceType.Weekly ? [startDate.DayOfWeek] : null,
                type == RecurrenceType.Monthly ? startDate.Day : null,
                startDate);

            var userId = Guid.NewGuid();
            return Activity.Create(
                new ActivityDraft(
                    new ActivityIdentity(userId, userId),
                    new ActivityDetails(
                        "Read a chapter",
                        null,
                        ActivityCategory.Studies,
                        Weight.Create(3),
                        Difficulty.Create(2)),
                    new ActivitySchedule(30, 20, recurrenceRule)),
                new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.Zero));
        }
    }
}
