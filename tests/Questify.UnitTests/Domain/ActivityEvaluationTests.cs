using Questify.Domain.Entities;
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
    public void CreateEvaluation_RejectsInvalidHash()
    {
        Assert.Throws<ArgumentException>(() => ActivityEvaluation.Create(
            ValidDraft(inputHash: new string('g', 64)), FixedNow));
        Assert.Throws<ArgumentException>(() => ActivityEvaluation.Create(
            ValidDraft(inputHash: new string('a', 63)), FixedNow));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    public void CreateEvaluation_RejectsConfidenceOutsideRange(decimal confidence)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ActivityEvaluation.Create(
            ValidDraft(confidence: confidence), FixedNow));
    }

    private static ActivityEvaluationDraft ValidDraft(
        int requestedWeight = 3,
        int requestedDifficulty = 3,
        int acceptedWeight = 2,
        int acceptedDifficulty = 4,
        string justification = "Ajuste justificado.",
        decimal? confidence = 0.9m,
        string inputHash = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa") =>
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
                "Fake",
                "fake-1",
                "v1"),
            new ActivityEvaluationResult(inputHash, 42));
}
