using Questify.Domain.Entities;
using System.Reflection;
using Xunit;

namespace Questify.UnitTests.Domain;

public sealed class ActivityEvaluationTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 1, 21, 0, 0, TimeSpan.FromHours(-3));

    [Fact]
    public void CreateEvaluation_PreservesRequestedAndAcceptedValues()
    {
        var evaluation = ActivityEvaluation.Create(
            new ActivityEvaluationDraft(
                new ActivityEvaluationValues(3, 3, 2, 4, true),
                new ActivityEvaluationMetadata(
                    "A dificuldade foi ajustada.",
                    0.9m,
                    "Fake",
                    "fake-1",
                    "v1"),
                new ActivityEvaluationResult(new string('a', 64), 42)),
            FixedNow);

        Assert.Equal(3, evaluation.RequestedWeight);
        Assert.Equal(2, evaluation.AcceptedWeight);
        Assert.True(evaluation.WasAdjusted);
        Assert.Equal(42, evaluation.XpRewardCalculated);
        Assert.Equal(FixedNow.UtcDateTime, evaluation.CreatedAt);
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(3, 6)]
    [InlineData(3, 0)]
    public void CreateEvaluation_RejectsValuesOutsideOneToFive(int requestedWeight, int acceptedDifficulty)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ActivityEvaluation.Create(
            ValidDraft(requestedWeight: requestedWeight, acceptedDifficulty: acceptedDifficulty), FixedNow));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void CreateEvaluation_RejectsMissingJustification(string justification)
    {
        Assert.Throws<ArgumentException>(() => ActivityEvaluation.Create(
            ValidDraft(justification: justification), FixedNow));
    }

    [Fact]
    public void CreateEvaluation_AcceptsJustificationAtMaximumLength()
    {
        var evaluation = ActivityEvaluation.Create(
            ValidDraft(justification: new string('a', 500)),
            FixedNow);

        Assert.Equal(500, evaluation.Justification.Length);
    }

    [Theory]
    [MemberData(nameof(ConfidenceBoundaries))]
    public void CreateEvaluation_AcceptsConfidenceBoundaries(decimal? confidence)
    {
        var evaluation = ActivityEvaluation.Create(ValidDraft(confidence: confidence), FixedNow);

        Assert.Equal(confidence, evaluation.Confidence);
    }

    public static IEnumerable<object?[]> ConfidenceBoundaries =>
    [
        [null],
        [0m],
        [1m]
    ];

    [Theory]
    [InlineData(nameof(ActivityEvaluationDraft.Provider))]
    [InlineData(nameof(ActivityEvaluationDraft.ModelId))]
    [InlineData(nameof(ActivityEvaluationDraft.CriteriaVersion))]
    public void CreateEvaluation_RejectsMissingRequiredMetadata(string field)
    {
        var draft = field switch
        {
            nameof(ActivityEvaluationDraft.Provider) => ValidDraft(provider: " "),
            nameof(ActivityEvaluationDraft.ModelId) => ValidDraft(modelId: "\t"),
            _ => ValidDraft(criteriaVersion: string.Empty)
        };

        Assert.Throws<ArgumentException>(() => ActivityEvaluation.Create(draft, FixedNow));
    }

    [Fact]
    public void CreateEvaluation_RejectsInvalidHash()
    {
        Assert.Throws<ArgumentException>(() => ActivityEvaluation.Create(
            ValidDraft(inputHash: new string('g', 64)), FixedNow));
        Assert.Throws<ArgumentException>(() => ActivityEvaluation.Create(
            ValidDraft(inputHash: new string('a', 63)), FixedNow));
    }

    [Fact]
    public void CreateEvaluation_RejectsUppercaseHash()
    {
        Assert.Throws<ArgumentException>(() => ActivityEvaluation.Create(
            ValidDraft(inputHash: new string('A', 64)), FixedNow));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    public void CreateEvaluation_RejectsConfidenceOutsideRange(decimal confidence)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ActivityEvaluation.Create(
            ValidDraft(confidence: confidence), FixedNow));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(100)]
    public void CreateEvaluation_AcceptsXpBoundaries(int xp)
    {
        var evaluation = ActivityEvaluation.Create(
            ValidDraft(xpRewardCalculated: xp),
            FixedNow);

        Assert.Equal(xp, evaluation.XpRewardCalculated);
    }

    [Fact]
    public void CreateEvaluation_DoesNotExposeMutationThroughPublicApi()
    {
        var evaluation = ActivityEvaluation.Create(ValidDraft(), FixedNow);
        var publicProperties = typeof(ActivityEvaluation)
            .GetProperties(BindingFlags.Instance | BindingFlags.Public);

        Assert.NotEmpty(publicProperties);
        Assert.All(publicProperties, property => Assert.Null(property.GetSetMethod(nonPublic: false)));
        Assert.Equal(3, evaluation.RequestedWeight);
        Assert.Equal("Ajuste justificado.", evaluation.Justification);
        Assert.Equal(42, evaluation.XpRewardCalculated);
    }

    private static ActivityEvaluationDraft ValidDraft(
        int requestedWeight = 3,
        int requestedDifficulty = 3,
        int acceptedWeight = 2,
        int acceptedDifficulty = 4,
        string justification = "Ajuste justificado.",
        decimal? confidence = 0.9m,
        string inputHash = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
        string provider = "Fake",
        string modelId = "fake-1",
        string criteriaVersion = "v1",
        int xpRewardCalculated = 42) =>
        new(
            new ActivityEvaluationValues(
                requestedWeight,
                requestedDifficulty,
                acceptedWeight,
                acceptedDifficulty,
                true),
            new ActivityEvaluationMetadata(
                justification,
                confidence,
                provider,
                modelId,
                criteriaVersion),
            new ActivityEvaluationResult(inputHash, xpRewardCalculated));
}
