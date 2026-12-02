using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Questify.Domain.Exceptions;

namespace Questify.Domain.ValueObjects;

public sealed record RecurrenceRule
{
    [SuppressMessage(
        "Major Code Smell",
        "S107:Methods should not have too many parameters",
        Justification = "The value-object constructor assigns the complete immutable contract.")]
    private RecurrenceRule(
        RecurrenceType type,
        DateOnly startDate,
        DateOnly? endDate,
        ImmutableArray<DayOfWeek> daysOfWeek,
        int? dayOfMonth)
    {
        Type = type;
        StartDate = startDate;
        EndDate = endDate;
        DaysOfWeek = daysOfWeek;
        DayOfMonth = dayOfMonth;
    }

    public RecurrenceType Type { get; }

    public DateOnly StartDate { get; }

    public DateOnly? EndDate { get; }

    public ImmutableArray<DayOfWeek> DaysOfWeek { get; }

    public int? DayOfMonth { get; }

    [SuppressMessage(
        "Major Code Smell",
        "S107:Methods should not have too many parameters",
        Justification = "The factory signature is defined by the recurrence-rule contract.")]
    public static RecurrenceRule Create(
        RecurrenceType type,
        DateOnly startDate,
        DateOnly? endDate,
        IEnumerable<DayOfWeek>? daysOfWeek,
        int? dayOfMonth,
        DateOnly today)
    {
        ValidateType(type);
        ValidateDates(startDate, endDate, today);
        var inputDays = daysOfWeek?.ToArray() ?? [];
        ValidateTypeParameters(type, endDate, inputDays, dayOfMonth);
        ValidateDays(type, inputDays);
        ValidateDayOfMonth(type, dayOfMonth);
        return new RecurrenceRule(type, startDate, endDate, NormalizeDays(inputDays), dayOfMonth);
    }

    public bool Equals(RecurrenceRule? other)
    {
        return other is not null
            && Type == other.Type
            && StartDate == other.StartDate
            && EndDate == other.EndDate
            && DayOfMonth == other.DayOfMonth
            && DaysOfWeek.SequenceEqual(other.DaysOfWeek);
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Type);
        hash.Add(StartDate);
        hash.Add(EndDate);
        hash.Add(DayOfMonth);
        foreach (var day in DaysOfWeek)
        {
            hash.Add(day);
        }

        return hash.ToHashCode();
    }

    private static DomainException Invalid(string message) => new("invalid_recurrence", message);

    private static void ValidateType(RecurrenceType type)
    {
        if (!Enum.IsDefined(type))
        {
            throw Invalid("The recurrence type is invalid.");
        }
    }

    private static void ValidateDates(DateOnly startDate, DateOnly? endDate, DateOnly today)
    {
        if (startDate < today)
        {
            throw Invalid("The recurrence start date cannot be before today.");
        }

        if (endDate < startDate)
        {
            throw Invalid("The recurrence end date cannot be before its start date.");
        }
    }

    [SuppressMessage(
        "Major Code Smell",
        "S107:Methods should not have too many parameters",
        Justification = "Validation receives the complete set of type-dependent parameters.")]
    private static void ValidateTypeParameters(
        RecurrenceType type,
        DateOnly? endDate,
        IReadOnlyCollection<DayOfWeek> days,
        int? dayOfMonth)
    {
        if (type == RecurrenceType.None)
        {
            ValidateNoneParameters(endDate, days, dayOfMonth);
        }

        if (type == RecurrenceType.Daily)
        {
            ValidateDailyParameters(days, dayOfMonth);
        }

        if (type == RecurrenceType.Weekly && dayOfMonth is not null)
        {
            throw Invalid("Weekly recurrence does not accept a day of month.");
        }

        if (type == RecurrenceType.Monthly && days.Count > 0)
        {
            throw Invalid("Monthly recurrence does not accept days of week.");
        }
    }

    private static void ValidateNoneParameters(
        DateOnly? endDate,
        IReadOnlyCollection<DayOfWeek> days,
        int? dayOfMonth)
    {
        if (endDate is not null || days.Count > 0 || dayOfMonth is not null)
        {
            throw Invalid("None recurrence does not accept additional parameters.");
        }
    }

    private static void ValidateDailyParameters(
        IReadOnlyCollection<DayOfWeek> days,
        int? dayOfMonth)
    {
        if (days.Count > 0 || dayOfMonth is not null)
        {
            throw Invalid("Daily recurrence does not accept days of week or a day of month.");
        }
    }

    private static void ValidateDays(RecurrenceType type, IReadOnlyCollection<DayOfWeek> days)
    {
        if (days.Any(day => !Enum.IsDefined(day)))
        {
            throw Invalid("The recurrence contains an invalid day of week.");
        }

        if (type == RecurrenceType.Weekly && days.Count == 0)
        {
            throw Invalid("Weekly recurrence requires at least one day of week.");
        }

        if (days.Count != days.Distinct().Count())
        {
            throw Invalid("Weekly recurrence cannot contain duplicate days of week.");
        }
    }

    private static void ValidateDayOfMonth(RecurrenceType type, int? dayOfMonth)
    {
        if (type == RecurrenceType.Monthly && (dayOfMonth is null || dayOfMonth is < 1 or > 31))
        {
            throw Invalid("Monthly recurrence requires a day from 1 to 31.");
        }
    }

    private static ImmutableArray<DayOfWeek> NormalizeDays(IReadOnlyCollection<DayOfWeek> days) =>
        days.OrderBy(static day => day).ToImmutableArray();
}
