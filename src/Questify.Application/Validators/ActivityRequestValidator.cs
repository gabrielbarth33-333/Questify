using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Domain.ValueObjects;

namespace Questify.Application.Validators;

public static class ActivityRequestValidator
{
    public static CreateActivityCommand ValidateAndNormalize(
        CreateActivityCommand command,
        DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(command);

        var title = NormalizeTitle(command.Title);
        var description = NormalizeDescription(command.Description);
        ValidateBasicFields(command);
        ValidateRecurrence(command.Recurrence, today);

        return command with
        {
            Title = title,
            Description = string.IsNullOrEmpty(description) ? null : description,
            Recurrence = command.Recurrence with
            {
                DaysOfWeek = command.Recurrence.DaysOfWeek?.ToArray()
            }
        };
    }

    private static string NormalizeTitle(string? title)
    {
        var normalized = title?.Trim() ?? string.Empty;
        if (normalized.Length is < 3 or > 100)
        {
            throw Invalid("O título deve ter entre 3 e 100 caracteres.");
        }

        return normalized;
    }

    private static string? NormalizeDescription(string? description)
    {
        var normalized = description?.Trim();
        if (normalized?.Length > 1000)
        {
            throw Invalid("A descrição deve ter no máximo 1000 caracteres.");
        }

        return string.IsNullOrEmpty(normalized) ? null : normalized;
    }

    private static void ValidateBasicFields(CreateActivityCommand command)
    {
        if (!Enum.IsDefined(command.Category))
        {
            throw Invalid("A categoria é inválida.");
        }

        if (command.EstimatedDurationMinutes is < 1 or > 1440)
        {
            throw Invalid("A duração deve estar entre 1 e 1440 minutos.");
        }

        if (command.Weight is < 1 or > 5 || command.Difficulty is < 1 or > 5)
        {
            throw Invalid("Peso e dificuldade devem estar entre 1 e 5.");
        }
    }

    private static void ValidateRecurrence(ActivityRecurrenceInput? recurrence, DateOnly today)
    {
        if (recurrence is null)
        {
            throw Invalid("A recorrência é obrigatória.");
        }

        try
        {
            _ = recurrence.ToRule(today);
        }
        catch (Domain.Exceptions.DomainException)
        {
            throw;
        }
        catch (Exception exception) when (exception is ArgumentException or ArgumentOutOfRangeException)
        {
            throw Invalid("A recorrência é inválida.");
        }
    }

    private static ValidationException Invalid(string message) =>
        new("validation_error", message);
}
