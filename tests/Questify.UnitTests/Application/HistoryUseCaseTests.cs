using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.UseCases.Users;
using Questify.Domain.ValueObjects;
using Xunit;

namespace Questify.UnitTests.Application;

public sealed class HistoryUseCaseTests
{
    [Fact]
    public async Task GetCompletionHistory_UsesAuthenticatedUserAndPreservesQueryResult()
    {
        var userId = Guid.NewGuid();
        var expected = new PagedResult<CompletionHistoryItem>(
            new[]
            {
                new CompletionHistoryItem(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    new DateOnly(2026, 12, 1),
                    new DateTime(2026, 12, 1, 15, 0, 0, DateTimeKind.Utc),
                    new DateOnly(2026, 12, 1),
                    42,
                    30,
                    ActivityCategory.Studies)
            },
            1,
            20,
            1);
        var query = new FakeCompletionQueries(expected);
        var useCase = new GetCompletionHistoryUseCase(
            new FakeCurrentUser(userId, true),
            query);

        var result = await useCase.ExecuteAsync(
            new CompletionHistoryFilter(
                Guid.NewGuid(),
                new PageRequest(),
                null,
                null,
                null),
            CancellationToken.None);

        Assert.Equal(expected, result);
        Assert.Equal(userId, query.Filter?.UserId);
    }

    [Fact]
    public async Task GetCompletionHistory_RejectsPageBelowOne()
    {
        var useCase = new GetCompletionHistoryUseCase(
            new FakeCurrentUser(Guid.NewGuid(), true),
            new FakeCompletionQueries());

        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            useCase.ExecuteAsync(
                new CompletionHistoryFilter(
                    Guid.Empty,
                    new PageRequest(0, 20),
                    null,
                    null,
                    null),
                CancellationToken.None));

        Assert.Equal("invalid_pagination", exception.Code);
    }

    [Fact]
    public async Task GetXpTransactionHistory_RejectsReversedDateRange()
    {
        var useCase = new GetXpTransactionHistoryUseCase(
            new FakeCurrentUser(Guid.NewGuid(), true),
            new FakeXpTransactionQueries());

        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            useCase.ExecuteAsync(
                new XpTransactionHistoryFilter(
                    Guid.Empty,
                    new PageRequest(),
                    new DateOnly(2026, 12, 2),
                    new DateOnly(2026, 12, 1)),
                CancellationToken.None));

        Assert.Equal("invalid_date_range", exception.Code);
    }

    private sealed class FakeCurrentUser(Guid userId, bool isAuthenticated) : ICurrentUser
    {
        public Guid UserId { get; } = userId;

        public bool IsAuthenticated { get; } = isAuthenticated;
    }

    private sealed class FakeCompletionQueries(
        PagedResult<CompletionHistoryItem>? result = null) : ICompletionQueries
    {
        public CompletionHistoryFilter? Filter { get; private set; }

        public Task<PagedResult<CompletionHistoryItem>> ExecuteAsync(
            CompletionHistoryFilter filter,
            CancellationToken cancellationToken)
        {
            Filter = filter;
            return Task.FromResult(result ?? new PagedResult<CompletionHistoryItem>(
                Array.Empty<CompletionHistoryItem>(),
                1,
                20,
                0));
        }
    }

    private sealed class FakeXpTransactionQueries : IXpTransactionQueries
    {
        public Task<PagedResult<XpTransactionHistoryItem>> ExecuteAsync(
            XpTransactionHistoryFilter filter,
            CancellationToken cancellationToken) =>
            Task.FromResult(new PagedResult<XpTransactionHistoryItem>(
                Array.Empty<XpTransactionHistoryItem>(),
                1,
                20,
                0));
    }
}
