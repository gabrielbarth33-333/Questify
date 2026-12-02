using FluentValidation;
using Questify.Application.DTOs;
using Questify.Domain.Exceptions;
using AppValidationException = Questify.Application.Exceptions.ValidationException;

namespace Questify.Application.Validators;

public sealed class ActivityRequestValidator : AbstractValidator<CreateActivityCommand>
{
    public ActivityRequestValidator(DateOnly today)
    {
        ConfigureBasicRules();
        ConfigureRecurrenceRule(today);
    }

    private void ConfigureBasicRules()
    {
        RuleFor(command => command.Title)
            .Must(title => title?.Trim().Length is >= 3 and <= 100)
            .WithMessage("O título deve ter entre 3 e 100 caracteres.");
        RuleFor(command => command.Description)
            .Must(description => description is null || description.Trim().Length <= 1000)
            .WithMessage("A descrição deve ter no máximo 1000 caracteres.");
        RuleFor(command => command.Category)
            .IsInEnum()
            .WithMessage("A categoria é inválida.");
        RuleFor(command => command.EstimatedDurationMinutes)
            .Must(duration => duration is null or >= 1 and <= 1440)
            .WithMessage("A duração deve estar entre 1 e 1440 minutos.");
        RuleFor(command => command.Weight)
            .InclusiveBetween(1, 5)
            .WithMessage("Peso e dificuldade devem estar entre 1 e 5.");
        RuleFor(command => command.Difficulty)
            .InclusiveBetween(1, 5)
            .WithMessage("Peso e dificuldade devem estar entre 1 e 5.");
    }

    private void ConfigureRecurrenceRule(DateOnly today)
    {
        RuleFor(command => command.Recurrence)
            .NotNull()
            .WithMessage("A recorrência é obrigatória.")
            .Custom((recurrence, context) =>
            {
                if (recurrence is null)
                {
                    return;
                }

                try
                {
                    _ = recurrence.ToRule(today);
                }
                catch (DomainException)
                {
                    throw;
                }
                catch (Exception exception) when (exception is ArgumentException or ArgumentOutOfRangeException)
                {
                    context.AddFailure("Recurrence", "A recorrência é inválida.");
                }
            });
    }

    public CreateActivityCommand ValidateAndNormalize(CreateActivityCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        var result = Validate(command);
        if (!result.IsValid)
        {
            throw new AppValidationException("validation_error", result.Errors[0].ErrorMessage);
        }

        var description = command.Description?.Trim();
        return command with
        {
            Title = command.Title.Trim(),
            Description = string.IsNullOrEmpty(description) ? null : description,
            Recurrence = command.Recurrence with
            {
                DaysOfWeek = command.Recurrence.DaysOfWeek?.ToArray()
            }
        };
    }
}
