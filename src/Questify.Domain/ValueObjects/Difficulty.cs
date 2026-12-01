using System.Diagnostics.CodeAnalysis;

namespace Questify.Domain.ValueObjects;

public readonly record struct Difficulty
{
    private Difficulty(int value) => Value = value;

    public int Value { get; }

    public static Difficulty Create(int value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 5);
        return new Difficulty(value);
    }

    [SuppressMessage(
        "Design",
        "CA2225:Operator overloads have named alternates",
        Justification = "Explicit int conversion is the approved value-object contract.")]
    public static explicit operator int(Difficulty difficulty) => difficulty.Value;
}
