using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Domain.ValueObjects;
using Questify.Infrastructure.AI;
using Xunit;

namespace Questify.UnitTests.Infrastructure;

public sealed class FakeActivityEvaluatorTests
{
    private readonly IActivityEvaluator evaluator = new FakeActivityEvaluator();

    [Fact]
    public async Task EvaluateAsync_AdjustMarkerChangesValues()
    {
        var result = await evaluator.EvaluateAsync(
            Request(title: "Treino [[ajustar]]", weight: 3, difficulty: 3),
            CancellationToken.None);

        Assert.Equal(2, result.RecommendedWeight);
        Assert.Equal(4, result.RecommendedDifficulty);
        Assert.Equal(1m, result.Confidence);
    }

    [Fact]
    public async Task EvaluateAsync_NormalTitlePreservesRequestedValues()
    {
        var result = await evaluator.EvaluateAsync(
            Request(title: "Treino", weight: 3, difficulty: 4),
            CancellationToken.None);

        Assert.Equal(3, result.RecommendedWeight);
        Assert.Equal(4, result.RecommendedDifficulty);
    }

    [Fact]
    public async Task EvaluateAsync_AdjustMarkerRespectsRatingLimits()
    {
        var low = await evaluator.EvaluateAsync(
            Request(title: "Treino [[ajustar]]", weight: 1, difficulty: 1),
            CancellationToken.None);
        var high = await evaluator.EvaluateAsync(
            Request(title: "Treino [[ajustar]]", weight: 5, difficulty: 5),
            CancellationToken.None);

        Assert.Equal(1, low.RecommendedWeight);
        Assert.Equal(2, low.RecommendedDifficulty);
        Assert.Equal(4, high.RecommendedWeight);
        Assert.Equal(5, high.RecommendedDifficulty);
    }

    [Fact]
    public async Task EvaluateAsync_SetsStableProviderMetadata()
    {
        var result = await evaluator.EvaluateAsync(Request(), CancellationToken.None);

        Assert.Equal("Fake", result.Provider);
        Assert.Equal("fake-1", result.ModelId);
        Assert.Equal("v1", result.CriteriaVersion);
    }

    [Fact]
    public async Task EvaluateAsync_FailureMarkerThrowsExternalServiceUnavailable()
    {
        var exception = await Assert.ThrowsAsync<ExternalServiceUnavailableException>(() =>
            evaluator.EvaluateAsync(Request(title: "Treino [[falha]]"), CancellationToken.None));

        Assert.Equal("ai_evaluation_unavailable", exception.Code);
    }

    [Fact]
    public async Task EvaluateAsync_HonorsCancellation()
    {
        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            evaluator.EvaluateAsync(Request(), cancellationTokenSource.Token));
    }

    [Fact]
    public void Request_DoesNotContainPersonalDataFields()
    {
        var propertyNames = typeof(ActivityEvaluationRequest)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();

        Assert.DoesNotContain("UserId", propertyNames);
        Assert.DoesNotContain("OwnerUserId", propertyNames);
        Assert.DoesNotContain("Email", propertyNames);
        Assert.DoesNotContain("DisplayName", propertyNames);
    }

    private static ActivityEvaluationRequest Request(
        string title = "Treino",
        int weight = 3,
        int difficulty = 3) =>
        new(title, "Descrição", ActivityCategory.Health, 30, weight, difficulty);
}
