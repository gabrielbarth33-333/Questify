diff --git a/src/Questify.Domain/Entities/UserProgress.cs b/src/Questify.Domain/Entities/UserProgress.cs
index c958dfb..cdf3370 100644
--- a/src/Questify.Domain/Entities/UserProgress.cs
+++ b/src/Questify.Domain/Entities/UserProgress.cs
@@ -1,3 +1,5 @@
+using Questify.Domain.Services;
+
 namespace Questify.Domain.Entities;

 public sealed class UserProgress
@@ -47,4 +49,53 @@ public sealed class UserProgress
             UpdatedAt = utcNow
         };
     }
+
+    public ProgressUpdateResult AddXp(int amount, DateTimeOffset now)
+    {
+        ArgumentOutOfRangeException.ThrowIfNegative(amount);
+
+        if (amount > 0 && TotalXp > long.MaxValue - amount)
+        {
+            throw new OverflowException("Adding the requested XP would overflow the total.");
+        }
+
+        var previousTotalXp = TotalXp;
+        var previousLevel = Level;
+        var currentTotalXp = previousTotalXp + amount;
+        var calculatedLevel = LevelCalculator.Calculate(currentTotalXp).Level;
+        var currentLevel = Math.Max(previousLevel, calculatedLevel);
+
+        TotalXp = currentTotalXp;
+        Level = currentLevel;
+        UpdatedAt = now.UtcDateTime;
+
+        return new ProgressUpdateResult(
+            previousTotalXp,
+            currentTotalXp,
+            previousLevel,
+            currentLevel,
+            currentLevel > previousLevel);
+    }
+
+    public void RegisterActivityDay(DateOnly activityDate)
+    {
+        if (LastActiveDate is { } lastActiveDate)
+        {
+            if (activityDate <= lastActiveDate)
+            {
+                return;
+            }
+
+            CurrentStreak = lastActiveDate.DayNumber == activityDate.DayNumber - 1
+                ? CurrentStreak + 1
+                : 1;
+        }
+        else
+        {
+            CurrentStreak = 1;
+        }
+
+        LastActiveDate = activityDate;
+        LongestStreak = Math.Max(LongestStreak, CurrentStreak);
+    }
 }
diff --git a/src/Questify.Domain/Interfaces/IRecurrenceStrategy.cs b/src/Questify.Domain/Interfaces/IRecurrenceStrategy.cs
new file mode 100644
index 0000000..04e39d6
--- /dev/null
+++ b/src/Questify.Domain/Interfaces/IRecurrenceStrategy.cs
@@ -0,0 +1,15 @@
+using Questify.Domain.ValueObjects;
+
+namespace Questify.Domain.Interfaces;
+
+public interface IRecurrenceStrategy
+{
+    bool IsOccurrenceOn(RecurrenceRule rule, DateOnly occurrenceDate);
+
+    IReadOnlyList<DateOnly> GetOccurrences(
+        RecurrenceRule rule,
+        DateOnly from,
+        DateOnly endDate);
+
+    decimal XpFactor(RecurrenceRule rule);
+}
diff --git a/src/Questify.Domain/Services/DailyRecurrenceStrategy.cs b/src/Questify.Domain/Services/DailyRecurrenceStrategy.cs
new file mode 100644
index 0000000..b36b72c
--- /dev/null
+++ b/src/Questify.Domain/Services/DailyRecurrenceStrategy.cs
@@ -0,0 +1,25 @@
+using Questify.Domain.Interfaces;
+using Questify.Domain.ValueObjects;
+
+namespace Questify.Domain.Services;
+
+public sealed class DailyRecurrenceStrategy : IRecurrenceStrategy
+{
+    public bool IsOccurrenceOn(RecurrenceRule rule, DateOnly occurrenceDate)
+    {
+        RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.Daily);
+        return occurrenceDate >= rule.StartDate && (rule.EndDate is null || occurrenceDate <= rule.EndDate.Value);
+    }
+
+    public IReadOnlyList<DateOnly> GetOccurrences(RecurrenceRule rule, DateOnly from, DateOnly endDate)
+    {
+        RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.Daily);
+        return RecurrenceStrategyValidation.GetOccurrences(from, endDate, occurrenceDate => IsOccurrenceOn(rule, occurrenceDate));
+    }
+
+    public decimal XpFactor(RecurrenceRule rule)
+    {
+        RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.Daily);
+        return 0.60m;
+    }
+}
diff --git a/src/Questify.Domain/Services/LocalDateCalculator.cs b/src/Questify.Domain/Services/LocalDateCalculator.cs
new file mode 100644
index 0000000..b229bc0
--- /dev/null
+++ b/src/Questify.Domain/Services/LocalDateCalculator.cs
@@ -0,0 +1,85 @@
+using System.Diagnostics.CodeAnalysis;
+
+namespace Questify.Domain.Services;
+
+public static class LocalDateCalculator
+{
+    public static DateOnly GetDate(TimeProvider timeProvider, string timeZoneId)
+    {
+        ArgumentNullException.ThrowIfNull(timeProvider);
+
+        if (string.IsNullOrWhiteSpace(timeZoneId))
+        {
+            throw new ArgumentException("Time zone is required.", nameof(timeZoneId));
+        }
+
+        var normalizedTimeZoneId = timeZoneId.Trim();
+        var timeZone = ResolveTimeZone(normalizedTimeZoneId);
+        var localNow = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), timeZone);
+
+        return DateOnly.FromDateTime(localNow.DateTime);
+    }
+
+    private static TimeZoneInfo ResolveTimeZone(string timeZoneId)
+    {
+        if (TryFindTimeZone(timeZoneId, out var timeZone))
+        {
+            return timeZone;
+        }
+
+        if (TryConvertIanaToWindows(timeZoneId, out var windowsId)
+            && TryFindTimeZone(windowsId, out timeZone))
+        {
+            return timeZone;
+        }
+
+        if (TryConvertWindowsToIana(timeZoneId, out var ianaId)
+            && TryFindTimeZone(ianaId, out timeZone))
+        {
+            return timeZone;
+        }
+
+        throw new ArgumentException(
+            $"Time zone '{timeZoneId}' is invalid.",
+            nameof(timeZoneId));
+    }
+
+    private static bool TryFindTimeZone(
+        string timeZoneId,
+        [NotNullWhen(true)] out TimeZoneInfo? timeZone)
+    {
+        try
+        {
+            timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
+            return true;
+        }
+        catch (TimeZoneNotFoundException)
+        {
+            timeZone = null;
+            return false;
+        }
+        catch (InvalidTimeZoneException)
+        {
+            timeZone = null;
+            return false;
+        }
+    }
+
+    private static bool TryConvertIanaToWindows(
+        string timeZoneId,
+        [NotNullWhen(true)] out string? windowsId)
+    {
+#pragma warning disable CA1416
+        return TimeZoneInfo.TryConvertIanaIdToWindowsId(timeZoneId, out windowsId);
+#pragma warning restore CA1416
+    }
+
+    private static bool TryConvertWindowsToIana(
+        string timeZoneId,
+        [NotNullWhen(true)] out string? ianaId)
+    {
+#pragma warning disable CA1416
+        return TimeZoneInfo.TryConvertWindowsIdToIanaId(timeZoneId, out ianaId);
+#pragma warning restore CA1416
+    }
+}
diff --git a/src/Questify.Domain/Services/MonthlyRecurrenceStrategy.cs b/src/Questify.Domain/Services/MonthlyRecurrenceStrategy.cs
new file mode 100644
index 0000000..409fc30
--- /dev/null
+++ b/src/Questify.Domain/Services/MonthlyRecurrenceStrategy.cs
@@ -0,0 +1,29 @@
+using Questify.Domain.Interfaces;
+using Questify.Domain.ValueObjects;
+
+namespace Questify.Domain.Services;
+
+public sealed class MonthlyRecurrenceStrategy : IRecurrenceStrategy
+{
+    public bool IsOccurrenceOn(RecurrenceRule rule, DateOnly occurrenceDate)
+    {
+        RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.Monthly);
+        var lastDay = DateTime.DaysInMonth(occurrenceDate.Year, occurrenceDate.Month);
+        var expectedDay = Math.Min(rule.DayOfMonth!.Value, lastDay);
+        return occurrenceDate >= rule.StartDate
+            && (rule.EndDate is null || occurrenceDate <= rule.EndDate.Value)
+            && occurrenceDate.Day == expectedDay;
+    }
+
+    public IReadOnlyList<DateOnly> GetOccurrences(RecurrenceRule rule, DateOnly from, DateOnly endDate)
+    {
+        RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.Monthly);
+        return RecurrenceStrategyValidation.GetOccurrences(from, endDate, occurrenceDate => IsOccurrenceOn(rule, occurrenceDate));
+    }
+
+    public decimal XpFactor(RecurrenceRule rule)
+    {
+        RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.Monthly);
+        return 1.00m;
+    }
+}
diff --git a/src/Questify.Domain/Services/NoneRecurrenceStrategy.cs b/src/Questify.Domain/Services/NoneRecurrenceStrategy.cs
new file mode 100644
index 0000000..d906d7a
--- /dev/null
+++ b/src/Questify.Domain/Services/NoneRecurrenceStrategy.cs
@@ -0,0 +1,72 @@
+using Questify.Domain.Interfaces;
+using Questify.Domain.ValueObjects;
+
+namespace Questify.Domain.Services;
+
+public sealed class NoneRecurrenceStrategy : IRecurrenceStrategy
+{
+    public bool IsOccurrenceOn(RecurrenceRule rule, DateOnly occurrenceDate)
+    {
+        RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.None);
+        return occurrenceDate == rule.StartDate;
+    }
+
+    public IReadOnlyList<DateOnly> GetOccurrences(RecurrenceRule rule, DateOnly from, DateOnly endDate)
+    {
+        RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.None);
+        RecurrenceStrategyValidation.ValidateInterval(from, endDate);
+        return rule.StartDate >= from && rule.StartDate <= endDate ? [rule.StartDate] : [];
+    }
+
+    public decimal XpFactor(RecurrenceRule rule)
+    {
+        RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.None);
+        return 1.00m;
+    }
+}
+
+internal static class RecurrenceStrategyValidation
+{
+    public static void RequireType(RecurrenceRule rule, RecurrenceType expected)
+    {
+        ArgumentNullException.ThrowIfNull(rule);
+        if (rule.Type != expected)
+        {
+            throw new ArgumentException("The recurrence rule type does not match this strategy.", nameof(rule));
+        }
+    }
+
+    public static void ValidateInterval(DateOnly from, DateOnly endDate)
+    {
+        ArgumentOutOfRangeException.ThrowIfGreaterThan(from, endDate, nameof(from));
+
+        ArgumentOutOfRangeException.ThrowIfGreaterThan(
+            endDate.DayNumber - from.DayNumber + 1,
+            62,
+            nameof(endDate));
+    }
+
+    [System.Diagnostics.CodeAnalysis.SuppressMessage(
+        "Major Code Smell",
+        "S107:Methods should not have too many parameters",
+        Justification = "The helper receives the complete recurrence evaluation context.")]
+    internal static List<DateOnly> GetOccurrences(
+        DateOnly from,
+        DateOnly endDate,
+        Func<DateOnly, bool> predicate)
+    {
+        ValidateInterval(from, endDate);
+        var occurrences = new List<DateOnly>();
+        var days = endDate.DayNumber - from.DayNumber + 1;
+        for (var offset = 0; offset < days; offset++)
+        {
+            var occurrenceDate = from.AddDays(offset);
+            if (predicate(occurrenceDate))
+            {
+                occurrences.Add(occurrenceDate);
+            }
+        }
+
+        return occurrences;
+    }
+}
diff --git a/src/Questify.Domain/Services/ProgressUpdateResult.cs b/src/Questify.Domain/Services/ProgressUpdateResult.cs
new file mode 100644
index 0000000..51757a3
--- /dev/null
+++ b/src/Questify.Domain/Services/ProgressUpdateResult.cs
@@ -0,0 +1,8 @@
+namespace Questify.Domain.Services;
+
+public sealed record ProgressUpdateResult(
+    long PreviousTotalXp,
+    long CurrentTotalXp,
+    int PreviousLevel,
+    int CurrentLevel,
+    bool LeveledUp);
diff --git a/src/Questify.Domain/Services/RecurrenceStrategyResolver.cs b/src/Questify.Domain/Services/RecurrenceStrategyResolver.cs
new file mode 100644
index 0000000..352d496
--- /dev/null
+++ b/src/Questify.Domain/Services/RecurrenceStrategyResolver.cs
@@ -0,0 +1,17 @@
+using Questify.Domain.Interfaces;
+using Questify.Domain.ValueObjects;
+
+namespace Questify.Domain.Services;
+
+public static class RecurrenceStrategyResolver
+{
+    public static IRecurrenceStrategy Resolve(RecurrenceType type) =>
+        type switch
+        {
+            RecurrenceType.None => new NoneRecurrenceStrategy(),
+            RecurrenceType.Daily => new DailyRecurrenceStrategy(),
+            RecurrenceType.Weekly => new WeeklyRecurrenceStrategy(),
+            RecurrenceType.Monthly => new MonthlyRecurrenceStrategy(),
+            _ => throw new ArgumentOutOfRangeException(nameof(type)),
+        };
+}
diff --git a/src/Questify.Domain/Services/WeeklyRecurrenceStrategy.cs b/src/Questify.Domain/Services/WeeklyRecurrenceStrategy.cs
new file mode 100644
index 0000000..42c97c2
--- /dev/null
+++ b/src/Questify.Domain/Services/WeeklyRecurrenceStrategy.cs
@@ -0,0 +1,34 @@
+using Questify.Domain.Interfaces;
+using Questify.Domain.ValueObjects;
+
+namespace Questify.Domain.Services;
+
+public sealed class WeeklyRecurrenceStrategy : IRecurrenceStrategy
+{
+    public bool IsOccurrenceOn(RecurrenceRule rule, DateOnly occurrenceDate)
+    {
+        RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.Weekly);
+        return occurrenceDate >= rule.StartDate
+            && (rule.EndDate is null || occurrenceDate <= rule.EndDate.Value)
+            && rule.DaysOfWeek.Contains(occurrenceDate.DayOfWeek);
+    }
+
+    public IReadOnlyList<DateOnly> GetOccurrences(RecurrenceRule rule, DateOnly from, DateOnly endDate)
+    {
+        RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.Weekly);
+        return RecurrenceStrategyValidation.GetOccurrences(from, endDate, occurrenceDate => IsOccurrenceOn(rule, occurrenceDate));
+    }
+
+    public decimal XpFactor(RecurrenceRule rule)
+    {
+        RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.Weekly);
+        return rule.DaysOfWeek.Length switch
+        {
+            1 => 0.90m,
+            <= 3 => 0.80m,
+            <= 6 => 0.70m,
+            7 => 0.60m,
+            _ => throw new ArgumentException("Weekly recurrence must contain at most seven days.", nameof(rule))
+        };
+    }
+}
diff --git a/src/Questify.Domain/Services/XpCalculator.cs b/src/Questify.Domain/Services/XpCalculator.cs
new file mode 100644
index 0000000..15cbbb7
--- /dev/null
+++ b/src/Questify.Domain/Services/XpCalculator.cs
@@ -0,0 +1,36 @@
+using Questify.Domain.ValueObjects;
+
+namespace Questify.Domain.Services;
+
+public static class XpCalculator
+{
+    private const decimal BaseXp = 10m;
+
+    public static int Calculate(
+        Weight weight,
+        Difficulty difficulty,
+        RecurrenceRule rule)
+    {
+        ArgumentNullException.ThrowIfNull(rule);
+
+        var difficultyMultiplier = difficulty.Value switch
+        {
+            1 => 1.00m,
+            2 => 1.25m,
+            3 => 1.50m,
+            4 => 1.75m,
+            5 => 2.00m,
+            _ => throw new ArgumentOutOfRangeException(nameof(difficulty))
+        };
+
+        var recurrenceFactor = RecurrenceStrategyResolver
+            .Resolve(rule.Type)
+            .XpFactor(rule);
+
+        var rawXp = BaseXp * weight.Value * difficultyMultiplier * recurrenceFactor;
+        return decimal.ToInt32(decimal.Round(
+            rawXp,
+            0,
+            MidpointRounding.AwayFromZero));
+    }
+}
diff --git a/src/Questify.Domain/ValueObjects/Difficulty.cs b/src/Questify.Domain/ValueObjects/Difficulty.cs
new file mode 100644
index 0000000..878ce23
--- /dev/null
+++ b/src/Questify.Domain/ValueObjects/Difficulty.cs
@@ -0,0 +1,23 @@
+using System.Diagnostics.CodeAnalysis;
+
+namespace Questify.Domain.ValueObjects;
+
+public readonly record struct Difficulty
+{
+    private Difficulty(int value) => Value = value;
+
+    public int Value { get; }
+
+    public static Difficulty Create(int value)
+    {
+        ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
+        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 5);
+        return new Difficulty(value);
+    }
+
+    [SuppressMessage(
+        "Design",
+        "CA2225:Operator overloads have named alternates",
+        Justification = "Explicit int conversion is the approved value-object contract.")]
+    public static explicit operator int(Difficulty difficulty) => difficulty.Value;
+}
diff --git a/src/Questify.Domain/ValueObjects/RecurrenceRule.cs b/src/Questify.Domain/ValueObjects/RecurrenceRule.cs
new file mode 100644
index 0000000..fa25b6d
--- /dev/null
+++ b/src/Questify.Domain/ValueObjects/RecurrenceRule.cs
@@ -0,0 +1,181 @@
+using System.Collections.Immutable;
+using System.Diagnostics.CodeAnalysis;
+using Questify.Domain.Exceptions;
+
+namespace Questify.Domain.ValueObjects;
+
+public sealed record RecurrenceRule
+{
+    [SuppressMessage(
+        "Major Code Smell",
+        "S107:Methods should not have too many parameters",
+        Justification = "The value-object constructor assigns the complete immutable contract.")]
+    private RecurrenceRule(
+        RecurrenceType type,
+        DateOnly startDate,
+        DateOnly? endDate,
+        ImmutableArray<DayOfWeek> daysOfWeek,
+        int? dayOfMonth)
+    {
+        Type = type;
+        StartDate = startDate;
+        EndDate = endDate;
+        DaysOfWeek = daysOfWeek;
+        DayOfMonth = dayOfMonth;
+    }
+
+    public RecurrenceType Type { get; }
+
+    public DateOnly StartDate { get; }
+
+    public DateOnly? EndDate { get; }
+
+    public ImmutableArray<DayOfWeek> DaysOfWeek { get; }
+
+    public int? DayOfMonth { get; }
+
+    [SuppressMessage(
+        "Major Code Smell",
+        "S107:Methods should not have too many parameters",
+        Justification = "The factory signature is defined by the recurrence-rule contract.")]
+    public static RecurrenceRule Create(
+        RecurrenceType type,
+        DateOnly startDate,
+        DateOnly? endDate,
+        IEnumerable<DayOfWeek>? daysOfWeek,
+        int? dayOfMonth,
+        DateOnly today)
+    {
+        ValidateType(type);
+        ValidateDates(startDate, endDate, today);
+        var inputDays = daysOfWeek?.ToArray() ?? [];
+        ValidateTypeParameters(type, endDate, inputDays, dayOfMonth);
+        ValidateDays(type, inputDays);
+        ValidateDayOfMonth(type, dayOfMonth);
+        return new RecurrenceRule(type, startDate, endDate, NormalizeDays(inputDays), dayOfMonth);
+    }
+
+    public bool Equals(RecurrenceRule? other)
+    {
+        return other is not null
+            && Type == other.Type
+            && StartDate == other.StartDate
+            && EndDate == other.EndDate
+            && DayOfMonth == other.DayOfMonth
+            && DaysOfWeek.SequenceEqual(other.DaysOfWeek);
+    }
+
+    public override int GetHashCode()
+    {
+        var hash = new HashCode();
+        hash.Add(Type);
+        hash.Add(StartDate);
+        hash.Add(EndDate);
+        hash.Add(DayOfMonth);
+        foreach (var day in DaysOfWeek)
+        {
+            hash.Add(day);
+        }
+
+        return hash.ToHashCode();
+    }
+
+    private static DomainException Invalid(string message) => new("invalid_recurrence", message);
+
+    private static void ValidateType(RecurrenceType type)
+    {
+        if (!Enum.IsDefined(type))
+        {
+            throw Invalid("The recurrence type is invalid.");
+        }
+    }
+
+    private static void ValidateDates(DateOnly startDate, DateOnly? endDate, DateOnly today)
+    {
+        if (startDate < today)
+        {
+            throw Invalid("The recurrence start date cannot be before today.");
+        }
+
+        if (endDate < startDate)
+        {
+            throw Invalid("The recurrence end date cannot be before its start date.");
+        }
+    }
+
+    [SuppressMessage(
+        "Major Code Smell",
+        "S107:Methods should not have too many parameters",
+        Justification = "Validation receives the complete set of type-dependent parameters.")]
+    private static void ValidateTypeParameters(
+        RecurrenceType type,
+        DateOnly? endDate,
+        IReadOnlyCollection<DayOfWeek> days,
+        int? dayOfMonth)
+    {
+        if (type == RecurrenceType.None)
+        {
+            ValidateNoneParameters(endDate, days, dayOfMonth);
+        }
+
+        if (type == RecurrenceType.Daily)
+        {
+            ValidateDailyParameters(days, dayOfMonth);
+        }
+
+        if (type == RecurrenceType.Weekly && dayOfMonth is not null)
+        {
+            throw Invalid("Weekly recurrence does not accept a day of month.");
+        }
+
+        if (type == RecurrenceType.Monthly && days.Count > 0)
+        {
+            throw Invalid("Monthly recurrence does not accept days of week.");
+        }
+    }
+
+    private static void ValidateNoneParameters(
+        DateOnly? endDate,
+        IReadOnlyCollection<DayOfWeek> days,
+        int? dayOfMonth)
+    {
+        if (endDate is not null || days.Count > 0 || dayOfMonth is not null)
+        {
+            throw Invalid("None recurrence does not accept additional parameters.");
+        }
+    }
+
+    private static void ValidateDailyParameters(
+        IReadOnlyCollection<DayOfWeek> days,
+        int? dayOfMonth)
+    {
+        if (days.Count > 0 || dayOfMonth is not null)
+        {
+            throw Invalid("Daily recurrence does not accept days of week or a day of month.");
+        }
+    }
+
+    private static void ValidateDays(RecurrenceType type, IReadOnlyCollection<DayOfWeek> days)
+    {
+        if (type == RecurrenceType.Weekly && days.Count == 0)
+        {
+            throw Invalid("Weekly recurrence requires at least one day of week.");
+        }
+
+        if (days.Count != days.Distinct().Count())
+        {
+            throw Invalid("Weekly recurrence cannot contain duplicate days of week.");
+        }
+    }
+
+    private static void ValidateDayOfMonth(RecurrenceType type, int? dayOfMonth)
+    {
+        if (type == RecurrenceType.Monthly && (dayOfMonth is null || dayOfMonth is < 1 or > 31))
+        {
+            throw Invalid("Monthly recurrence requires a day from 1 to 31.");
+        }
+    }
+
+    private static ImmutableArray<DayOfWeek> NormalizeDays(IReadOnlyCollection<DayOfWeek> days) =>
+        days.OrderBy(static day => day).ToImmutableArray();
+}
diff --git a/src/Questify.Domain/ValueObjects/RecurrenceType.cs b/src/Questify.Domain/ValueObjects/RecurrenceType.cs
new file mode 100644
index 0000000..145cfd4
--- /dev/null
+++ b/src/Questify.Domain/ValueObjects/RecurrenceType.cs
@@ -0,0 +1,9 @@
+namespace Questify.Domain.ValueObjects;
+
+public enum RecurrenceType
+{
+    None = 0,
+    Daily = 1,
+    Weekly = 2,
+    Monthly = 3
+}
diff --git a/src/Questify.Domain/ValueObjects/Weight.cs b/src/Questify.Domain/ValueObjects/Weight.cs
new file mode 100644
index 0000000..892d392
--- /dev/null
+++ b/src/Questify.Domain/ValueObjects/Weight.cs
@@ -0,0 +1,23 @@
+using System.Diagnostics.CodeAnalysis;
+
+namespace Questify.Domain.ValueObjects;
+
+public readonly record struct Weight
+{
+    private Weight(int value) => Value = value;
+
+    public int Value { get; }
+
+    public static Weight Create(int value)
+    {
+        ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
+        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 5);
+        return new Weight(value);
+    }
+
+    [SuppressMessage(
+        "Design",
+        "CA2225:Operator overloads have named alternates",
+        Justification = "Explicit int conversion is the approved value-object contract.")]
+    public static explicit operator int(Weight weight) => weight.Value;
+}
diff --git a/tests/Questify.UnitTests/Domain/LevelCalculatorTests.cs b/tests/Questify.UnitTests/Domain/LevelCalculatorTests.cs
index 3cbf637..2907686 100644
--- a/tests/Questify.UnitTests/Domain/LevelCalculatorTests.cs
+++ b/tests/Questify.UnitTests/Domain/LevelCalculatorTests.cs
@@ -13,6 +13,7 @@ public sealed class LevelCalculatorTests
     [InlineData(299L, 2, 199L, 200L, 99.5)]
     [InlineData(300L, 3, 0L, 300L, 0)]
     [InlineData(4499L, 9, 899L, 900L, 99.89)]
+    [InlineData(2801L, 8, 1L, 800L, 0.12)]
     [InlineData(4500L, 10, 0L, 1000L, 0)]
     [InlineData(495000L, 100, 0L, null, null)]
     [InlineData(1000000L, 100, 505000L, null, null)]
diff --git a/tests/Questify.UnitTests/Domain/LocalDateCalculatorTests.cs b/tests/Questify.UnitTests/Domain/LocalDateCalculatorTests.cs
new file mode 100644
index 0000000..7426fe5
--- /dev/null
+++ b/tests/Questify.UnitTests/Domain/LocalDateCalculatorTests.cs
@@ -0,0 +1,81 @@
+using Questify.Domain.Services;
+using Xunit;
+
+namespace Questify.UnitTests.Domain;
+
+public sealed class LocalDateCalculatorTests
+{
+    [Fact]
+    public void GetDate_UsesSaoPauloTimezoneAcrossUtcDayBoundary()
+    {
+        var provider = new FakeTimeProvider(
+            new DateTimeOffset(2026, 12, 1, 1, 0, 0, TimeSpan.Zero));
+
+        var date = LocalDateCalculator.GetDate(provider, "America/Sao_Paulo");
+
+        Assert.Equal(new DateOnly(2026, 11, 30), date);
+    }
+
+    [Fact]
+    public void GetDate_UsesTokyoTimezoneWhenLocalDateIsAheadOfUtc()
+    {
+        var provider = new FakeTimeProvider(
+            new DateTimeOffset(2026, 11, 30, 23, 0, 0, TimeSpan.Zero));
+
+        var date = LocalDateCalculator.GetDate(provider, "Asia/Tokyo");
+
+        Assert.Equal(new DateOnly(2026, 12, 1), date);
+    }
+
+    [Fact]
+    public void GetDate_UsesAucklandTimezoneAcrossUtcDayBoundary()
+    {
+        var provider = new FakeTimeProvider(
+            new DateTimeOffset(2026, 12, 1, 11, 0, 0, TimeSpan.Zero));
+
+        var date = LocalDateCalculator.GetDate(provider, "Pacific/Auckland");
+
+        Assert.Equal(new DateOnly(2026, 12, 2), date);
+    }
+
+    [Fact]
+    public void GetDate_UsesDaylightSavingOffsetInNewYork()
+    {
+        var provider = new FakeTimeProvider(
+            new DateTimeOffset(2026, 7, 1, 3, 0, 0, TimeSpan.Zero));
+
+        var date = LocalDateCalculator.GetDate(provider, "America/New_York");
+
+        Assert.Equal(new DateOnly(2026, 6, 30), date);
+    }
+
+    [Fact]
+    public void GetDate_ResolvesWindowsTimezoneIdentifier()
+    {
+        var provider = new FakeTimeProvider(
+            new DateTimeOffset(2026, 7, 1, 3, 0, 0, TimeSpan.Zero));
+
+        var date = LocalDateCalculator.GetDate(provider, "Eastern Standard Time");
+
+        Assert.Equal(new DateOnly(2026, 6, 30), date);
+    }
+
+    [Theory]
+    [InlineData(null)]
+    [InlineData("")]
+    [InlineData("   ")]
+    [InlineData("Invalid/TimeZone")]
+    public void GetDate_RejectsMissingOrInvalidTimezone(string? timeZoneId)
+    {
+        var provider = new FakeTimeProvider(
+            new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
+
+        Assert.Throws<ArgumentException>(
+            () => LocalDateCalculator.GetDate(provider, timeZoneId!));
+    }
+
+    private sealed class FakeTimeProvider(DateTimeOffset utcNow) : TimeProvider
+    {
+        public override DateTimeOffset GetUtcNow() => utcNow;
+    }
+}
diff --git a/tests/Questify.UnitTests/Domain/RecurrenceStrategyTests.cs b/tests/Questify.UnitTests/Domain/RecurrenceStrategyTests.cs
new file mode 100644
index 0000000..cb9c07c
--- /dev/null
+++ b/tests/Questify.UnitTests/Domain/RecurrenceStrategyTests.cs
@@ -0,0 +1,197 @@
+using Questify.Domain.Services;
+using Questify.Domain.ValueObjects;
+using Xunit;
+
+namespace Questify.UnitTests.Domain;
+
+public sealed class RecurrenceStrategyTests
+{
+    [Theory]
+    [InlineData(2026, 12, 1, true)]
+    [InlineData(2026, 12, 2, true)]
+    [InlineData(2026, 11, 30, false)]
+    public void DailyStrategy_MatchesDatesFromStart(int year, int month, int day, bool expected)
+    {
+        var rule = CreateRule(RecurrenceType.Daily, new DateOnly(2026, 12, 1));
+
+        Assert.Equal(expected, new DailyRecurrenceStrategy().IsOccurrenceOn(rule, new DateOnly(year, month, day)));
+    }
+
+    [Theory]
+    [InlineData(2026, 12, 1, true)]
+    [InlineData(2026, 12, 2, false)]
+    [InlineData(2026, 11, 30, false)]
+    public void NoneStrategy_OnlyMatchesStartDate(int year, int month, int day, bool expected)
+    {
+        var rule = CreateRule(RecurrenceType.None, new DateOnly(2026, 12, 1));
+
+        Assert.Equal(expected, new NoneRecurrenceStrategy().IsOccurrenceOn(rule, new DateOnly(year, month, day)));
+    }
+
+    [Fact]
+    public void NoneStrategy_GetOccurrencesReturnsOnlyStartDateWhenIncluded()
+    {
+        var rule = CreateRule(RecurrenceType.None, new DateOnly(2026, 12, 2));
+
+        Assert.Equal(
+            [new DateOnly(2026, 12, 2)],
+            new NoneRecurrenceStrategy().GetOccurrences(
+                rule,
+                new DateOnly(2026, 12, 1),
+                new DateOnly(2026, 12, 3)));
+    }
+
+    [Fact]
+    public void DailyStrategy_StopsAtEndDate()
+    {
+        var rule = RecurrenceRule.Create(
+            RecurrenceType.Daily,
+            new DateOnly(2026, 12, 1),
+            new DateOnly(2026, 12, 2),
+            null,
+            null,
+            new DateOnly(2026, 12, 1));
+
+        var strategy = new DailyRecurrenceStrategy();
+
+        Assert.True(strategy.IsOccurrenceOn(rule, new DateOnly(2026, 12, 2)));
+        Assert.False(strategy.IsOccurrenceOn(rule, new DateOnly(2026, 12, 3)));
+    }
+
+    [Theory]
+    [InlineData(2026, 12, 1, true)]
+    [InlineData(2026, 12, 2, false)]
+    [InlineData(2026, 12, 7, true)]
+    [InlineData(2026, 12, 8, true)]
+    [InlineData(2026, 12, 21, true)]
+    public void WeeklyStrategy_MatchesConfiguredDaysWithinRange(int year, int month, int day, bool expected)
+    {
+        var rule = CreateRule(
+            RecurrenceType.Weekly,
+            new DateOnly(2026, 12, 1),
+            days: [DayOfWeek.Monday, DayOfWeek.Tuesday]);
+
+        Assert.Equal(expected, new WeeklyRecurrenceStrategy().IsOccurrenceOn(rule, new DateOnly(year, month, day)));
+    }
+
+    [Theory]
+    [InlineData(1, 0.90)]
+    [InlineData(2, 0.80)]
+    [InlineData(3, 0.80)]
+    [InlineData(4, 0.70)]
+    [InlineData(6, 0.70)]
+    [InlineData(7, 0.60)]
+    public void WeeklyStrategy_XpFactorDependsOnSelectedDayCount(int dayCount, decimal expected)
+    {
+        var days = Enum.GetValues<DayOfWeek>().Take(dayCount);
+        var rule = CreateRule(RecurrenceType.Weekly, new DateOnly(2026, 12, 1), days: days);
+
+        Assert.Equal(expected, new WeeklyRecurrenceStrategy().XpFactor(rule));
+    }
+
+    [Theory]
+    [InlineData(2026, 2, 28, true)]
+    [InlineData(2026, 2, 27, false)]
+    [InlineData(2026, 4, 30, true)]
+    [InlineData(2026, 4, 29, false)]
+    [InlineData(2026, 12, 31, true)]
+    [InlineData(2026, 12, 30, false)]
+    [InlineData(2028, 2, 29, true)]
+    public void MonthlyStrategy_ClampsDayToLastDayOfMonth(int year, int month, int day, bool expected)
+    {
+        var rule = CreateRule(RecurrenceType.Monthly, new DateOnly(2026, 1, 1), dayOfMonth: 31);
+
+        Assert.Equal(expected, new MonthlyRecurrenceStrategy().IsOccurrenceOn(rule, new DateOnly(year, month, day)));
+    }
+
+    [Theory]
+    [InlineData(29, 2026, 2, 28, true)]
+    [InlineData(30, 2026, 4, 30, true)]
+    [InlineData(31, 2026, 2, 28, true)]
+    public void MonthlyStrategy_ClampsConfiguredDays29To31(
+        int configuredDay,
+        int year,
+        int month,
+        int actualDay,
+        bool expected)
+    {
+        var rule = CreateRule(RecurrenceType.Monthly, new DateOnly(2026, 1, 1), dayOfMonth: configuredDay);
+
+        Assert.Equal(expected, new MonthlyRecurrenceStrategy().IsOccurrenceOn(rule, new DateOnly(year, month, actualDay)));
+    }
+
+    [Fact]
+    public void Strategies_RespectEndDate()
+    {
+        var rule = RecurrenceRule.Create(
+            RecurrenceType.Weekly,
+            new DateOnly(2026, 12, 1),
+            new DateOnly(2026, 12, 7),
+            [DayOfWeek.Tuesday],
+            null,
+            new DateOnly(2026, 12, 1));
+
+        Assert.True(new WeeklyRecurrenceStrategy().IsOccurrenceOn(rule, new DateOnly(2026, 12, 1)));
+        Assert.False(new WeeklyRecurrenceStrategy().IsOccurrenceOn(rule, new DateOnly(2026, 12, 8)));
+    }
+
+    [Fact]
+    public void GetOccurrences_IsInclusiveAndRejectsInvalidIntervals()
+    {
+        var rule = CreateRule(RecurrenceType.Daily, new DateOnly(2026, 12, 2));
+        var strategy = new DailyRecurrenceStrategy();
+
+        Assert.Equal(
+            [new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 4)],
+            strategy.GetOccurrences(rule, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 4)));
+
+        Assert.Throws<ArgumentOutOfRangeException>(
+            () => strategy.GetOccurrences(rule, new DateOnly(2026, 12, 4), new DateOnly(2026, 12, 1)));
+        Assert.Throws<ArgumentOutOfRangeException>(
+            () => strategy.GetOccurrences(rule, new DateOnly(2026, 12, 1), new DateOnly(2027, 2, 1)));
+    }
+
+    [Theory]
+    [InlineData(RecurrenceType.None, 1.00)]
+    [InlineData(RecurrenceType.Daily, 0.60)]
+    [InlineData(RecurrenceType.Monthly, 1.00)]
+    public void Resolver_ReturnsStrategyWithExpectedXpFactor(RecurrenceType type, decimal expected)
+    {
+        var rule = CreateRule(type, new DateOnly(2026, 12, 1), null, type == RecurrenceType.Monthly ? 15 : null);
+
+        Assert.Equal(expected, RecurrenceStrategyResolver.Resolve(type).XpFactor(rule));
+    }
+
+    [Fact]
+    public void Resolver_RejectsInvalidType()
+    {
+        Assert.Throws<ArgumentOutOfRangeException>(() => RecurrenceStrategyResolver.Resolve((RecurrenceType)99));
+    }
+
+    [Theory]
+    [InlineData(RecurrenceType.None, typeof(NoneRecurrenceStrategy))]
+    [InlineData(RecurrenceType.Daily, typeof(DailyRecurrenceStrategy))]
+    [InlineData(RecurrenceType.Weekly, typeof(WeeklyRecurrenceStrategy))]
+    [InlineData(RecurrenceType.Monthly, typeof(MonthlyRecurrenceStrategy))]
+    public void Resolver_ReturnsStrategyForEachDefinedType(RecurrenceType type, Type expectedType)
+    {
+        Assert.IsType(expectedType, RecurrenceStrategyResolver.Resolve(type));
+    }
+
+    [Fact]
+    public void Strategy_RejectsRuleOfAnotherType()
+    {
+        var rule = CreateRule(RecurrenceType.Daily, new DateOnly(2026, 12, 1));
+
+        Assert.Throws<ArgumentException>(() => new WeeklyRecurrenceStrategy().IsOccurrenceOn(rule, rule.StartDate));
+    }
+
+    private static RecurrenceRule CreateRule(
+        RecurrenceType type,
+        DateOnly startDate,
+        IEnumerable<DayOfWeek>? days = null,
+        int? dayOfMonth = null)
+    {
+        return RecurrenceRule.Create(type, startDate, null, days, dayOfMonth, startDate);
+    }
+}
diff --git a/tests/Questify.UnitTests/Domain/UserProgressTests.cs b/tests/Questify.UnitTests/Domain/UserProgressTests.cs
index 5548c69..2aa7408 100644
--- a/tests/Questify.UnitTests/Domain/UserProgressTests.cs
+++ b/tests/Questify.UnitTests/Domain/UserProgressTests.cs
@@ -34,4 +34,163 @@ public sealed class UserProgressTests
     {
         Assert.Equal(typeof(long), typeof(UserProgress).GetProperty(nameof(UserProgress.TotalXp))!.PropertyType);
     }
+
+    [Fact]
+    public void AddXp_UpdatesTotalXpLevelAndReportsLevelUp()
+    {
+        var progress = UserProgress.Create(
+            Guid.NewGuid(),
+            new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
+        var now = new DateTimeOffset(2026, 12, 1, 15, 30, 0, TimeSpan.FromHours(-3));
+
+        var result = progress.AddXp(100, now);
+
+        Assert.Equal(0L, result.PreviousTotalXp);
+        Assert.Equal(100L, result.CurrentTotalXp);
+        Assert.Equal(1, result.PreviousLevel);
+        Assert.Equal(2, result.CurrentLevel);
+        Assert.True(result.LeveledUp);
+        Assert.Equal(100L, progress.TotalXp);
+        Assert.Equal(2, progress.Level);
+        Assert.Equal(now.UtcDateTime, progress.UpdatedAt);
+    }
+
+    [Fact]
+    public void AddXp_WithZeroAmountPreservesProgressAndUpdatesTimestamp()
+    {
+        var progress = UserProgress.Create(Guid.NewGuid(), DateTimeOffset.UtcNow);
+        var now = new DateTimeOffset(2026, 12, 2, 1, 0, 0, TimeSpan.Zero);
+
+        var result = progress.AddXp(0, now);
+
+        Assert.Equal(0L, result.PreviousTotalXp);
+        Assert.Equal(0L, result.CurrentTotalXp);
+        Assert.Equal(1, result.PreviousLevel);
+        Assert.Equal(1, result.CurrentLevel);
+        Assert.False(result.LeveledUp);
+        Assert.Equal(now.UtcDateTime, progress.UpdatedAt);
+    }
+
+    [Fact]
+    public void AddXp_MultipleIncrementsReportEachPreviousAndCurrentTotal()
+    {
+        var progress = UserProgress.Create(Guid.NewGuid(), DateTimeOffset.UtcNow);
+
+        var first = progress.AddXp(50, DateTimeOffset.UtcNow);
+        var second = progress.AddXp(50, DateTimeOffset.UtcNow);
+
+        Assert.Equal(0L, first.PreviousTotalXp);
+        Assert.Equal(50L, first.CurrentTotalXp);
+        Assert.Equal(50L, second.PreviousTotalXp);
+        Assert.Equal(100L, second.CurrentTotalXp);
+        Assert.Equal(2, progress.Level);
+    }
+
+    [Fact]
+    public void AddXp_RejectsNegativeAmount()
+    {
+        var progress = UserProgress.Create(Guid.NewGuid(), DateTimeOffset.UtcNow);
+
+        var exception = Assert.Throws<ArgumentOutOfRangeException>(
+            () => progress.AddXp(-1, DateTimeOffset.UtcNow));
+
+        Assert.Equal("amount", exception.ParamName);
+    }
+
+    [Fact]
+    public void AddXp_RejectsOverflowWithoutChangingProgress()
+    {
+        var progress = UserProgress.Create(Guid.NewGuid(), DateTimeOffset.UtcNow);
+        OverrideProperty(progress, nameof(UserProgress.TotalXp), long.MaxValue);
+        var before = progress.UpdatedAt;
+
+        Assert.Throws<OverflowException>(() => progress.AddXp(1, DateTimeOffset.UtcNow));
+
+        Assert.Equal(long.MaxValue, progress.TotalXp);
+        Assert.Equal(1, progress.Level);
+        Assert.Equal(before, progress.UpdatedAt);
+    }
+
+    [Fact]
+    public void AddXp_AtMaximumLevelDoesNotLowerLevel()
+    {
+        var progress = UserProgress.Create(Guid.NewGuid(), DateTimeOffset.UtcNow);
+        OverrideProperty(progress, nameof(UserProgress.TotalXp), long.MaxValue);
+        OverrideProperty(progress, nameof(UserProgress.Level), 100);
+
+        var result = progress.AddXp(0, DateTimeOffset.UtcNow);
+
+        Assert.Equal(100, result.PreviousLevel);
+        Assert.Equal(100, result.CurrentLevel);
+        Assert.False(result.LeveledUp);
+        Assert.Equal(100, progress.Level);
+    }
+
+    [Fact]
+    public void RegisterActivityDay_ConsecutiveDaysIncrementCurrentAndLongest()
+    {
+        var progress = CreateProgress(1, 1, new DateOnly(2026, 12, 1));
+
+        progress.RegisterActivityDay(new DateOnly(2026, 12, 2));
+
+        Assert.Equal(2, progress.CurrentStreak);
+        Assert.Equal(2, progress.LongestStreak);
+        Assert.Equal(new DateOnly(2026, 12, 2), progress.LastActiveDate);
+    }
+
+    [Fact]
+    public void RegisterActivityDay_IgnoresSameAndOlderDates()
+    {
+        var progress = CreateProgress(3, 5, new DateOnly(2026, 12, 2));
+
+        progress.RegisterActivityDay(new DateOnly(2026, 12, 2));
+        progress.RegisterActivityDay(new DateOnly(2026, 12, 1));
+
+        Assert.Equal(3, progress.CurrentStreak);
+        Assert.Equal(5, progress.LongestStreak);
+        Assert.Equal(new DateOnly(2026, 12, 2), progress.LastActiveDate);
+    }
+
+    [Fact]
+    public void RegisterActivityDay_AfterGapResetsCurrentStreak()
+    {
+        var progress = CreateProgress(4, 4, new DateOnly(2026, 12, 1));
+
+        progress.RegisterActivityDay(new DateOnly(2026, 12, 4));
+
+        Assert.Equal(1, progress.CurrentStreak);
+        Assert.Equal(4, progress.LongestStreak);
+        Assert.Equal(new DateOnly(2026, 12, 4), progress.LastActiveDate);
+    }
+
+    [Fact]
+    public void RegisterActivityDay_FirstActivityStartsStreakAtOne()
+    {
+        var progress = UserProgress.Create(Guid.NewGuid(), DateTimeOffset.UtcNow);
+
+        progress.RegisterActivityDay(new DateOnly(2026, 12, 1));
+
+        Assert.Equal(1, progress.CurrentStreak);
+        Assert.Equal(1, progress.LongestStreak);
+        Assert.Equal(new DateOnly(2026, 12, 1), progress.LastActiveDate);
+    }
+
+    private static UserProgress CreateProgress(
+        int currentStreak,
+        int longestStreak,
+        DateOnly? lastActiveDate)
+    {
+        var progress = UserProgress.Create(Guid.NewGuid(), DateTimeOffset.UtcNow);
+        OverrideProperty(progress, nameof(UserProgress.CurrentStreak), currentStreak);
+        OverrideProperty(progress, nameof(UserProgress.LongestStreak), longestStreak);
+        OverrideProperty(progress, nameof(UserProgress.LastActiveDate), lastActiveDate);
+        return progress;
+    }
+
+    private static void OverrideProperty<TValue>(object target, string propertyName, TValue value)
+    {
+        var property = target.GetType().GetProperty(propertyName)
+            ?? throw new InvalidOperationException($"Property '{propertyName}' not found.");
+        property.SetValue(target, value);
+    }
 }
diff --git a/tests/Questify.UnitTests/Domain/ValueObjects/DifficultyTests.cs b/tests/Questify.UnitTests/Domain/ValueObjects/DifficultyTests.cs
new file mode 100644
index 0000000..46c0eea
--- /dev/null
+++ b/tests/Questify.UnitTests/Domain/ValueObjects/DifficultyTests.cs
@@ -0,0 +1,45 @@
+using Questify.Domain.ValueObjects;
+using Xunit;
+
+namespace Questify.UnitTests.Domain.ValueObjects;
+
+public sealed class DifficultyTests
+{
+    [Theory]
+    [InlineData(1)]
+    [InlineData(3)]
+    [InlineData(5)]
+    public void CreateDifficulty_AcceptsValuesFromOneToFive(int value)
+    {
+        var difficulty = Difficulty.Create(value);
+
+        Assert.Equal(value, difficulty.Value);
+        Assert.Equal(difficulty, Difficulty.Create(value));
+    }
+
+    [Theory]
+    [InlineData(0)]
+    [InlineData(6)]
+    public void CreateDifficulty_RejectsValuesOutsideRange(int value)
+    {
+        var exception = Assert.Throws<ArgumentOutOfRangeException>(
+            () => Difficulty.Create(value));
+
+        Assert.Equal("value", exception.ParamName);
+    }
+
+    [Fact]
+    public void Difficulty_EqualityIsByValue()
+    {
+        Assert.Equal(Difficulty.Create(2), Difficulty.Create(2));
+        Assert.NotEqual(Difficulty.Create(2), Difficulty.Create(4));
+    }
+
+    [Fact]
+    public void Difficulty_ExplicitlyConvertsToInt()
+    {
+        var value = (int)Difficulty.Create(4);
+
+        Assert.Equal(4, value);
+    }
+}
diff --git a/tests/Questify.UnitTests/Domain/ValueObjects/RecurrenceRuleTests.cs b/tests/Questify.UnitTests/Domain/ValueObjects/RecurrenceRuleTests.cs
new file mode 100644
index 0000000..733f4b6
--- /dev/null
+++ b/tests/Questify.UnitTests/Domain/ValueObjects/RecurrenceRuleTests.cs
@@ -0,0 +1,182 @@
+using Questify.Domain.Exceptions;
+using Questify.Domain.ValueObjects;
+using Xunit;
+
+namespace Questify.UnitTests.Domain.ValueObjects;
+
+public sealed class RecurrenceRuleTests
+{
+    [Fact]
+    public void CreateDaily_DefaultsToEmptyDaysAndNoDayOfMonth()
+    {
+        var rule = RecurrenceRule.Create(
+            RecurrenceType.Daily,
+            new DateOnly(2026, 12, 1),
+            null,
+            null,
+            null,
+            new DateOnly(2026, 12, 1));
+
+        Assert.Equal(RecurrenceType.Daily, rule.Type);
+        Assert.Equal(new DateOnly(2026, 12, 1), rule.StartDate);
+        Assert.Empty(rule.DaysOfWeek);
+        Assert.Null(rule.DayOfMonth);
+    }
+
+    [Fact]
+    public void CreateWeekly_SortsDaysAndRejectsDuplicateInputs()
+    {
+        var rule = RecurrenceRule.Create(
+            RecurrenceType.Weekly,
+            new DateOnly(2026, 12, 1),
+            null,
+            [DayOfWeek.Friday, DayOfWeek.Monday],
+            null,
+            new DateOnly(2026, 12, 1));
+
+        Assert.Equal([DayOfWeek.Monday, DayOfWeek.Friday], rule.DaysOfWeek.ToArray());
+    }
+
+    [Theory]
+    [InlineData((RecurrenceType)99)]
+    public void Create_RejectsInvalidTypes(RecurrenceType type)
+    {
+        var exception = Assert.Throws<DomainException>(() =>
+            RecurrenceRule.Create(type, new DateOnly(2026, 12, 1), null, null, null, new DateOnly(2026, 12, 1)));
+
+        AssertInvalidRecurrence(exception);
+    }
+
+    [Fact]
+    public void Create_RejectsStartDateBeforeToday()
+    {
+        var exception = Assert.Throws<DomainException>(() =>
+            RecurrenceRule.Create(RecurrenceType.Daily, new DateOnly(2026, 11, 30), null, null, null, new DateOnly(2026, 12, 1)));
+
+        AssertInvalidRecurrence(exception);
+    }
+
+    [Fact]
+    public void Create_RejectsEndDateBeforeStartDate()
+    {
+        var exception = Assert.Throws<DomainException>(() =>
+            RecurrenceRule.Create(RecurrenceType.Weekly, new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 9), [DayOfWeek.Monday], null, new DateOnly(2026, 12, 1)));
+
+        AssertInvalidRecurrence(exception);
+    }
+
+    [Fact]
+    public void Create_AllowsEndDateForDaily()
+    {
+        var rule = RecurrenceRule.Create(
+            RecurrenceType.Daily,
+            new DateOnly(2026, 12, 1),
+            new DateOnly(2026, 12, 2),
+            null,
+            null,
+            new DateOnly(2026, 12, 1));
+
+        Assert.Equal(new DateOnly(2026, 12, 2), rule.EndDate);
+    }
+
+    [Fact]
+    public void Create_AllowsNoneWithoutAdditionalParameters()
+    {
+        var rule = RecurrenceRule.Create(
+            RecurrenceType.None,
+            new DateOnly(2026, 12, 1),
+            null,
+            null,
+            null,
+            new DateOnly(2026, 12, 1));
+
+        Assert.Equal(RecurrenceType.None, rule.Type);
+    }
+
+    [Theory]
+    [MemberData(nameof(NoneAdditionalParameters))]
+    public void Create_RejectsAdditionalParametersForNone(
+        DateOnly? endDate,
+        IEnumerable<DayOfWeek>? days,
+        int? dayOfMonth)
+    {
+        var exception = Assert.Throws<DomainException>(() =>
+            RecurrenceRule.Create(
+                RecurrenceType.None,
+                new DateOnly(2026, 12, 1),
+                endDate,
+                days,
+                dayOfMonth,
+                new DateOnly(2026, 12, 1)));
+
+        AssertInvalidRecurrence(exception);
+    }
+
+    [Fact]
+    public void Create_RejectsWeeklyWithoutDays()
+    {
+        var exception = Assert.Throws<DomainException>(() =>
+            RecurrenceRule.Create(RecurrenceType.Weekly, new DateOnly(2026, 12, 1), null, null, null, new DateOnly(2026, 12, 1)));
+
+        AssertInvalidRecurrence(exception);
+    }
+
+    [Fact]
+    public void Create_RejectsWeeklyDuplicateDays()
+    {
+        var exception = Assert.Throws<DomainException>(() =>
+            RecurrenceRule.Create(RecurrenceType.Weekly, new DateOnly(2026, 12, 1), null, [DayOfWeek.Monday, DayOfWeek.Monday], null, new DateOnly(2026, 12, 1)));
+
+        AssertInvalidRecurrence(exception);
+    }
+
+    [Fact]
+    public void Create_RejectsDayOfWeekForDaily()
+    {
+        var exception = Assert.Throws<DomainException>(() =>
+            RecurrenceRule.Create(RecurrenceType.Daily, new DateOnly(2026, 12, 1), null, [DayOfWeek.Monday], null, new DateOnly(2026, 12, 1)));
+
+        AssertInvalidRecurrence(exception);
+    }
+
+    [Fact]
+    public void Create_RejectsMonthlyWithoutDay()
+    {
+        var exception = Assert.Throws<DomainException>(() =>
+            RecurrenceRule.Create(RecurrenceType.Monthly, new DateOnly(2026, 12, 1), null, null, null, new DateOnly(2026, 12, 1)));
+
+        AssertInvalidRecurrence(exception);
+    }
+
+    [Theory]
+    [InlineData(0)]
+    [InlineData(32)]
+    public void Create_RejectsMonthlyDayOutsideCalendarRange(int dayOfMonth)
+    {
+        var exception = Assert.Throws<DomainException>(() =>
+            RecurrenceRule.Create(RecurrenceType.Monthly, new DateOnly(2026, 12, 1), null, null, dayOfMonth, new DateOnly(2026, 12, 1)));
+
+        AssertInvalidRecurrence(exception);
+    }
+
+    [Fact]
+    public void Create_EqualityUsesNormalizedValues()
+    {
+        var first = RecurrenceRule.Create(RecurrenceType.Weekly, new DateOnly(2026, 12, 1), null, [DayOfWeek.Friday, DayOfWeek.Monday], null, new DateOnly(2026, 12, 1));
+        var second = RecurrenceRule.Create(RecurrenceType.Weekly, new DateOnly(2026, 12, 1), null, [DayOfWeek.Monday, DayOfWeek.Friday], null, new DateOnly(2026, 12, 1));
+
+        Assert.Equal(first, second);
+    }
+
+    private static void AssertInvalidRecurrence(DomainException exception)
+    {
+        Assert.Equal("invalid_recurrence", exception.Code);
+    }
+
+    public static IEnumerable<object?[]> NoneAdditionalParameters =>
+    [
+        [new DateOnly(2026, 12, 2), null, null],
+        [null, new[] { DayOfWeek.Monday }, null],
+        [null, null, 1]
+    ];
+}
diff --git a/tests/Questify.UnitTests/Domain/ValueObjects/WeightTests.cs b/tests/Questify.UnitTests/Domain/ValueObjects/WeightTests.cs
new file mode 100644
index 0000000..7326916
--- /dev/null
+++ b/tests/Questify.UnitTests/Domain/ValueObjects/WeightTests.cs
@@ -0,0 +1,45 @@
+using Questify.Domain.ValueObjects;
+using Xunit;
+
+namespace Questify.UnitTests.Domain.ValueObjects;
+
+public sealed class WeightTests
+{
+    [Theory]
+    [InlineData(1)]
+    [InlineData(3)]
+    [InlineData(5)]
+    public void CreateWeight_AcceptsValuesFromOneToFive(int value)
+    {
+        var weight = Weight.Create(value);
+
+        Assert.Equal(value, weight.Value);
+        Assert.Equal(weight, Weight.Create(value));
+    }
+
+    [Theory]
+    [InlineData(0)]
+    [InlineData(6)]
+    public void CreateWeight_RejectsValuesOutsideRange(int value)
+    {
+        var exception = Assert.Throws<ArgumentOutOfRangeException>(
+            () => Weight.Create(value));
+
+        Assert.Equal("value", exception.ParamName);
+    }
+
+    [Fact]
+    public void Weight_EqualityIsByValue()
+    {
+        Assert.Equal(Weight.Create(2), Weight.Create(2));
+        Assert.NotEqual(Weight.Create(2), Weight.Create(4));
+    }
+
+    [Fact]
+    public void Weight_ExplicitlyConvertsToInt()
+    {
+        var value = (int)Weight.Create(4);
+
+        Assert.Equal(4, value);
+    }
+}
diff --git a/tests/Questify.UnitTests/Domain/XpCalculatorTests.cs b/tests/Questify.UnitTests/Domain/XpCalculatorTests.cs
new file mode 100644
index 0000000..fedd794
--- /dev/null
+++ b/tests/Questify.UnitTests/Domain/XpCalculatorTests.cs
@@ -0,0 +1,154 @@
+using Questify.Domain.Services;
+using Questify.Domain.ValueObjects;
+using Xunit;
+
+namespace Questify.UnitTests.Domain;
+
+public sealed class XpCalculatorTests
+{
+    [Theory]
+    [InlineData(1, 1, RecurrenceType.Daily, 0, 6)]
+    [InlineData(1, 2, RecurrenceType.Daily, 0, 8)]
+    [InlineData(3, 3, RecurrenceType.None, 0, 45)]
+    [InlineData(3, 2, RecurrenceType.Weekly, 3, 30)]
+    [InlineData(2, 4, RecurrenceType.Weekly, 1, 32)]
+    [InlineData(4, 3, RecurrenceType.Daily, 0, 36)]
+    [InlineData(5, 5, RecurrenceType.None, 0, 100)]
+    [InlineData(5, 5, RecurrenceType.Monthly, 0, 100)]
+    [InlineData(2, 1, RecurrenceType.Weekly, 4, 14)]
+    [InlineData(4, 5, RecurrenceType.Weekly, 7, 48)]
+    [InlineData(3, 4, RecurrenceType.Monthly, 0, 53)]
+    public void Calculate_ReturnsDocumentedXp(
+        int weight,
+        int difficulty,
+        RecurrenceType type,
+        int weeklyDayCount,
+        int expected)
+    {
+        var result = XpCalculator.Calculate(
+            Weight.Create(weight),
+            Difficulty.Create(difficulty),
+            CreateRule(type, WeeklyDays(weeklyDayCount)));
+
+        Assert.Equal(expected, result);
+    }
+
+    [Theory]
+    [InlineData(1, 2, RecurrenceType.Daily, 0, 8)]
+    [InlineData(3, 4, RecurrenceType.None, 0, 53)]
+    public void Calculate_RoundsMidpointsAwayFromZero(
+        int weight,
+        int difficulty,
+        RecurrenceType type,
+        int weeklyDayCount,
+        int expected)
+    {
+        Assert.Equal(
+            expected,
+            XpCalculator.Calculate(
+                Weight.Create(weight),
+                Difficulty.Create(difficulty),
+                CreateRule(type, WeeklyDays(weeklyDayCount))));
+    }
+
+    [Fact]
+    public void Calculate_AlwaysStaysBetweenSixAndOneHundred()
+    {
+        foreach (var weight in Enumerable.Range(1, 5))
+        foreach (var difficulty in Enumerable.Range(1, 5))
+        foreach (var rule in ValidRulesWithAllFactors())
+        {
+            var xp = XpCalculator.Calculate(
+                Weight.Create(weight),
+                Difficulty.Create(difficulty),
+                rule);
+
+            Assert.InRange(xp, 6, 100);
+        }
+    }
+
+    [Fact]
+    public void Calculate_IsMonotonicForWeight()
+    {
+        foreach (var difficulty in Enumerable.Range(1, 5))
+        foreach (var rule in ValidRulesWithAllFactors())
+        {
+            var previous = 0;
+            foreach (var weight in Enumerable.Range(1, 5))
+            {
+                var xp = XpCalculator.Calculate(
+                    Weight.Create(weight),
+                    Difficulty.Create(difficulty),
+                    rule);
+
+                Assert.True(xp >= previous);
+                previous = xp;
+            }
+        }
+    }
+
+    [Fact]
+    public void Calculate_IsMonotonicForDifficulty()
+    {
+        foreach (var weight in Enumerable.Range(1, 5))
+        foreach (var rule in ValidRulesWithAllFactors())
+        {
+            var previous = 0;
+            foreach (var difficulty in Enumerable.Range(1, 5))
+            {
+                var xp = XpCalculator.Calculate(
+                    Weight.Create(weight),
+                    Difficulty.Create(difficulty),
+                    rule);
+
+                Assert.True(xp >= previous);
+                previous = xp;
+            }
+        }
+    }
+
+    private static IEnumerable<RecurrenceRule> ValidRulesWithAllFactors()
+    {
+        yield return CreateRule(RecurrenceType.None);
+        yield return CreateRule(RecurrenceType.Daily);
+        yield return CreateRule(RecurrenceType.Monthly);
+        yield return CreateRule(RecurrenceType.Weekly, [DayOfWeek.Monday]);
+        yield return CreateRule(RecurrenceType.Weekly, [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday]);
+        yield return CreateRule(
+            RecurrenceType.Weekly,
+            [
+                DayOfWeek.Monday,
+                DayOfWeek.Tuesday,
+                DayOfWeek.Wednesday,
+                DayOfWeek.Thursday
+            ]);
+        yield return CreateRule(
+            RecurrenceType.Weekly,
+            [
+                DayOfWeek.Monday,
+                DayOfWeek.Tuesday,
+                DayOfWeek.Wednesday,
+                DayOfWeek.Thursday,
+                DayOfWeek.Friday,
+                DayOfWeek.Saturday,
+                DayOfWeek.Sunday
+            ]);
+    }
+
+    private static RecurrenceRule CreateRule(
+        RecurrenceType type,
+        IEnumerable<DayOfWeek>? days = null)
+    {
+        var date = new DateOnly(2026, 12, 1);
+        return RecurrenceRule.Create(
+            type,
+            date,
+            null,
+            days ?? (type == RecurrenceType.Weekly ? [DayOfWeek.Monday] : null),
+            type == RecurrenceType.Monthly ? 15 : null,
+            date);
+    }
+
+    private static IEnumerable<DayOfWeek>? WeeklyDays(int count) =>
+        count == 0 ? null : Enum.GetValues<DayOfWeek>().Take(count);
+}
