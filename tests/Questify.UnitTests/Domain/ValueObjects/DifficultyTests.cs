using Questify.Domain.ValueObjects;
using Xunit;

namespace Questify.UnitTests.Domain.ValueObjects;

public sealed class DifficultyTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    public void CreateDifficulty_AcceptsValuesFromOneToFive(int value)
    {
        var difficulty = Difficulty.Create(value);

        Assert.Equal(value, difficulty.Value);
        Assert.Equal(difficulty, Difficulty.Create(value));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void CreateDifficulty_RejectsValuesOutsideRange(int value)
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => Difficulty.Create(value));

        Assert.Equal("value", exception.ParamName);
    }

    [Fact]
    public void Difficulty_EqualityIsByValue()
    {
        Assert.Equal(Difficulty.Create(2), Difficulty.Create(2));
        Assert.NotEqual(Difficulty.Create(2), Difficulty.Create(4));
    }

    [Fact]
    public void Difficulty_ExplicitlyConvertsToInt()
    {
        var value = (int)Difficulty.Create(4);

        Assert.Equal(4, value);
    }

    [Fact]
    public void DefaultDifficulty_IsRejectedWhenValueIsUsed()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = default(Difficulty).Value);
    }
}
