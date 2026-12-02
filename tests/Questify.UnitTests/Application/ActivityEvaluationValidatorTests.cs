using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.Validators;
using Xunit;

namespace Questify.UnitTests.Application;

public sealed class ActivityEvaluationValidatorTests
{
    [Fact]
    public void ValidateAndNormalize_ReturnsTrimmedValidResult()
    {
        var result = new ActivityEvaluationResultValidator().ValidateAndNormalize(
            new ActivityEvaluationResult(3, 4, "  Justificativa válida.  ", 0.8m, " Fake ", " fake-1 ", " v1 "));

        Assert.Equal(3, result.RecommendedWeight);
        Assert.Equal(4, result.RecommendedDifficulty);
        Assert.Equal("Justificativa válida.", result.Justification);
        Assert.Equal(0.8m, result.Confidence);
        Assert.Equal("Fake", result.Provider);
        Assert.Equal("fake-1", result.ModelId);
        Assert.Equal("v1", result.CriteriaVersion);
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(6, 3)]
    [InlineData(3, 0)]
    [InlineData(3, 6)]
    public void ValidateAndNormalize_RejectsRatingsOutsideOneToFive(int weight, int difficulty)
    {
        Assert.Throws<ValidationException>(() =>
            new ActivityEvaluationResultValidator().ValidateAndNormalize(
                new ActivityEvaluationResult(weight, difficulty, "Justificativa.", 0.5m, "Fake", "fake-1", "v1")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateAndNormalize_RejectsMissingJustification(string? justification)
    {
        Assert.Throws<ValidationException>(() =>
            new ActivityEvaluationResultValidator().ValidateAndNormalize(
                new ActivityEvaluationResult(3, 3, justification!, 0.5m, "Fake", "fake-1", "v1")));
    }

    [Fact]
    public void ValidateAndNormalize_TruncatesJustificationToFiveHundredCharacters()
    {
        var result = new ActivityEvaluationResultValidator().ValidateAndNormalize(
            new ActivityEvaluationResult(3, 3, new string('a', 501), 0.5m, "Fake", "fake-1", "v1"));

        Assert.Equal(500, result.Justification.Length);
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    public void ValidateAndNormalize_RejectsConfidenceOutsideZeroToOne(decimal confidence)
    {
        Assert.Throws<ValidationException>(() =>
            new ActivityEvaluationResultValidator().ValidateAndNormalize(
                new ActivityEvaluationResult(3, 3, "Justificativa.", confidence, "Fake", "fake-1", "v1")));
    }

    [Theory]
    [InlineData(nameof(ActivityEvaluationResult.Provider))]
    [InlineData(nameof(ActivityEvaluationResult.ModelId))]
    [InlineData(nameof(ActivityEvaluationResult.CriteriaVersion))]
    public void ValidateAndNormalize_RejectsMissingMetadata(string field)
    {
        var result = field switch
        {
            nameof(ActivityEvaluationResult.Provider) =>
                new ActivityEvaluationResult(3, 3, "Justificativa.", 0.5m, " ", "fake-1", "v1"),
            nameof(ActivityEvaluationResult.ModelId) =>
                new ActivityEvaluationResult(3, 3, "Justificativa.", 0.5m, "Fake", "\t", "v1"),
            _ =>
                new ActivityEvaluationResult(3, 3, "Justificativa.", 0.5m, "Fake", "fake-1", string.Empty)
        };

        Assert.Throws<ValidationException>(() => new ActivityEvaluationResultValidator().ValidateAndNormalize(result));
    }
}
