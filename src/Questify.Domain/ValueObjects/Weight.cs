using System.Diagnostics.CodeAnalysis;

namespace Questify.Domain.ValueObjects;

public readonly record struct Weight
{
    private readonly int _value;

    private Weight(int value) => _value = value;

    public int Value
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(_value, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(_value, 5);
            return _value;
        }
    }

    public static Weight Create(int value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 5);
        return new Weight(value);
    }

    [SuppressMessage(
        "Design",
        "CA2225:Operator overloads have named alternates",
        Justification = "Explicit int conversion is the approved value-object contract.")]
    public static explicit operator int(Weight weight) => weight.Value;
}
