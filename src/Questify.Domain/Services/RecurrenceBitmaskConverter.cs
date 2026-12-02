using System.Collections.Immutable;

namespace Questify.Domain.Services;

public static class RecurrenceBitmaskConverter
{
    public static short ToBitmask(ImmutableArray<DayOfWeek> days)
    {
        var mask = 0;
        foreach (var day in days)
        {
            mask |= GetBit(day);
        }

        return (short)mask;
    }

    public static ImmutableArray<DayOfWeek> FromBitmask(short mask)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(mask, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(mask, 127);

        var days = ImmutableArray.CreateBuilder<DayOfWeek>();
        foreach (var (day, bit) in DayBits)
        {
            if ((mask & bit) != 0)
            {
                days.Add(day);
            }
        }

        return days.ToImmutable();
    }

    private static int GetBit(DayOfWeek day) =>
        day switch
        {
            DayOfWeek.Monday => 1,
            DayOfWeek.Tuesday => 2,
            DayOfWeek.Wednesday => 4,
            DayOfWeek.Thursday => 8,
            DayOfWeek.Friday => 16,
            DayOfWeek.Saturday => 32,
            DayOfWeek.Sunday => 64,
            _ => throw new ArgumentOutOfRangeException(nameof(day), day, "The day of week is invalid.")
        };

    private static readonly (DayOfWeek Day, int Bit)[] DayBits =
    [
        (DayOfWeek.Monday, 1),
        (DayOfWeek.Tuesday, 2),
        (DayOfWeek.Wednesday, 4),
        (DayOfWeek.Thursday, 8),
        (DayOfWeek.Friday, 16),
        (DayOfWeek.Saturday, 32),
        (DayOfWeek.Sunday, 64)
    ];
}
