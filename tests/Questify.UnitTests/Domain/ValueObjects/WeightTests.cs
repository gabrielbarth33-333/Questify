using Questify.Domain.ValueObjects;
using Xunit;

namespace Questify.UnitTests.Domain.ValueObjects;

public sealed class WeightTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    public void CreateWeight_AcceptsValuesFromOneToFive(int value)
    {
        var weight = Weight.Create(value);

        Assert.Equal(value, weight.Value);
        Assert.Equal(weight, Weight.Create(value));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void CreateWeight_RejectsValuesOutsideRange(int value)
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => Weight.Create(value));

        Assert.Equal("value", exception.ParamName);
    }

    [Fact]
    public void Weight_EqualityIsByValue()
    {
        Assert.Equal(Weight.Create(2), Weight.Create(2));
        Assert.NotEqual(Weight.Create(2), Weight.Create(4));
    }

    [Fact]
    public void Weight_ExplicitlyConvertsToInt()
    {
        var value = (int)Weight.Create(4);

        Assert.Equal(4, value);
    }

    [Fact]
    public void DefaultWeight_IsRejectedWhenValueIsUsed()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = default(Weight).Value);
    }
}
