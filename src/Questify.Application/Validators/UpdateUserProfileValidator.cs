using Questify.Application.DTOs;
using Questify.Application.Exceptions;

namespace Questify.Application.Validators;

public static class UpdateUserProfileValidator
{
    public static UpdateUserProfileCommand ValidateAndNormalize(UpdateUserProfileCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        var displayName = command.DisplayName?.Trim() ?? string.Empty;
        var timeZoneId = command.TimeZoneId?.Trim() ?? string.Empty;

        if (displayName.Length is < 2 or > 60)
        {
            throw new ValidationException(
                "validation_error",
                "Nome de exibição deve ter entre 2 e 60 caracteres.");
        }

        if (!TimeZoneIdValidator.IsValid(timeZoneId))
        {
            throw new ValidationException("validation_error", "Time zone inválido.");
        }

        return command with
        {
            DisplayName = displayName,
            TimeZoneId = timeZoneId
        };
    }
}
