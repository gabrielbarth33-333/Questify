using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.UseCases.Activities;
using Questify.Domain.Entities;
using Questify.Domain.Services;
using Questify.Domain.ValueObjects;
using Xunit;

namespace Questify.UnitTests.Application;

public sealed class AgendaTests
{
    [Theory]
    [InlineData(-1, false, RecurrenceType.Daily, AgendaStatus.Missed)]
    [InlineData(0, false, RecurrenceType.Daily, AgendaStatus.Pending)]
    [InlineData(0, true, RecurrenceType.Daily, AgendaStatus.Completed)]
    [InlineData(1, false, RecurrenceType.Daily, AgendaStatus.Upcoming)]
    public void ResolveStatus_ReturnsExpectedStatus(
        int dayOffset,
        bool completed,
        RecurrenceType type,
        AgendaStatus expected)
    {
        var status = AgendaStatusResolver.Resolve(
            dayOffset,
            completed,
            type,
            isUniqueAvailableToday: false);

        Assert.Equal(expected, status);
    }

    [Fact]
    public async Task GetOccurrences_UsesUserLocalDateAndMarksCompletedDates()
    {
        var userId = Guid.NewGuid();
        var activity = CreateActivity(userId, new DateOnly(2026, 12, 1));
        var repository = new FakeCompletionRepository(
            activity.Id,
            userId,
            new[] { new DateOnly(2026, 12, 2) });
        var useCase = new GetActivityOccurrencesUseCase(
            new FakeCurrentUser(userId),
            new FakeActivityRepository(activity),
            repository);

        var result = await useCase.ExecuteAsync(
            new GetOccurrencesQuery(
                activity.Id,
                new DateOnly(2026, 12, 2),
                new DateOnly(2026, 12, 3)),
            CancellationToken.None);

        Assert.Equal(
            new[] { new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 3) },
            result.Select(item => item.Date));
        Assert.True(result[0].IsCompleted);
        Assert.False(result[1].IsCompleted);
    }

    [Fact]
    public void ResolveStatus_ReturnsCompletedForACompletedGroupOccurrence()
    {
        var status = AgendaStatusResolver.Resolve(
            dayOffset: 0,
            completed: true,
            RecurrenceType.Daily,
            isUniqueAvailableToday: false);

        Assert.Equal(AgendaStatus.Completed, status);
    }

    [Fact]
    public void EffectiveStreak_IsZeroAfterALocalDayGap()
    {
        var effective = EffectiveStreakCalculator.Calculate(
            currentStreak: 4,
            lastActiveDate: new DateOnly(2026, 12, 1),
            today: new DateOnly(2026, 12, 3));

        Assert.Equal(0, effective);
    }

    [Fact]
    public void LocalDateCalculator_UsesTheUserTimeZone()
    {
        var utcNow = new DateTimeOffset(2026, 12, 1, 15, 30, 0, TimeSpan.Zero);

        var localDate = LocalDateCalculator.GetDate(utcNow, "Asia/Tokyo");

        Assert.Equal(new DateOnly(2026, 12, 2), localDate);
    }

    private static Activity CreateActivity(Guid userId, DateOnly startDate)
    {
        var rule = RecurrenceRule.Create(
            RecurrenceType.Daily,
            startDate,
            endDate: null,
            daysOfWeek: null,
            dayOfMonth: null,
            today: startDate);
        return Activity.Create(
            new ActivityDraft(
                new ActivityIdentity(userId, userId),
                new ActivityDetails(
                    "Agenda",
                    "Descrição",
                    ActivityCategory.Studies,
                    Weight.Create(3),
                    Difficulty.Create(3)),
                new ActivitySchedule(30, 10, rule)),
            new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));
    }

    private sealed class FakeCurrentUser(Guid userId) : ICurrentUser
    {
        public Guid UserId { get; } = userId;

        public bool IsAuthenticated => true;
    }

    private sealed class FakeActivityRepository(Activity activity) : IActivityRepository
    {
        public Task<int> CountActiveByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken) =>
            Task.FromResult(0);

        public Task<int> CountActiveByGroupAsync(Guid groupId, CancellationToken cancellationToken) =>
            Task.FromResult(0);

        public Task AddAsync(
            Activity activity,
            ActivityEvaluation evaluation,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task<Activity?> FindOwnedByIdAsync(
            Guid ownerUserId,
            Guid activityId,
            CancellationToken cancellationToken) =>
            Task.FromResult<Activity?>(
                activity.OwnerUserId == ownerUserId
                    && activity.Id == activityId
                    ? activity
                    : null);

        public Task<IReadOnlyList<Activity>> ListOwnedAsync(
            Guid ownerUserId,
            ActivityStatus? status,
            ActivityCategory? category,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Activity>>([]);

        public Task<IReadOnlyList<ActivityEvaluation>> ListEvaluationsAsync(
            Guid ownerUserId,
            Guid activityId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ActivityEvaluation>>([]);

        public Task<ActivityEvaluation?> FindLatestEvaluationAsync(
            Guid ownerUserId,
            Guid activityId,
            CancellationToken cancellationToken) =>
            Task.FromResult<ActivityEvaluation?>(null);

        public Task AddEvaluationAsync(
            Guid activityId,
            ActivityEvaluation evaluation,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private sealed class FakeCompletionRepository : ICompletionRepository
    {
        private readonly Guid _activityId;
        private readonly Guid _userId;
        private readonly IReadOnlyCollection<DateOnly> _completedDates;

        public FakeCompletionRepository(
            Guid activityId,
            Guid userId,
            IReadOnlyCollection<DateOnly> completedDates)
        {
            _activityId = activityId;
            _userId = userId;
            _completedDates = completedDates;
        }

        public Task AddAsync(ActivityCompletion completion, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task<ActivityCompletion?> GetByOccurrenceAsync(
            Guid activityId,
            Guid userId,
            DateOnly occurrenceDate,
            CancellationToken cancellationToken) =>
            Task.FromResult<ActivityCompletion?>(null);

        public Task<bool> ExistsAsync(
            Guid activityId,
            Guid userId,
            DateOnly occurrenceDate,
            CancellationToken cancellationToken) =>
            Task.FromResult(
                _activityId == activityId
                && _userId == userId
                && _completedDates.Contains(occurrenceDate));

        public Task<int> SumXpAwardedOnLocalDateAsync(
            Guid userId,
            DateOnly localDate,
            CancellationToken cancellationToken) =>
            Task.FromResult(0);

        public Task<int> CountAsync(
            CompletionHistoryFilter filter,
            CancellationToken cancellationToken) =>
            Task.FromResult(0);

        public Task<IReadOnlyList<ActivityCompletion>> ListAsync(
            CompletionHistoryFilter filter,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ActivityCompletion>>([]);
    }
}
