using System.Diagnostics.CodeAnalysis;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;

namespace Questify.Application.Validators;

public static class LoginValidator
{
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "Identity values are normalized to lowercase by design.")]
    public static LoginCommand ValidateAndNormalize(LoginCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (string.IsNullOrWhiteSpace(command.EmailOrUsername))
        {
            throw new ValidationException("validation_error", "E-mail ou username é obrigatório.");
        }

        if (string.IsNullOrWhiteSpace(command.Password))
        {
            throw new ValidationException("validation_error", "Senha é obrigatória.");
        }

        return command with
        {
            EmailOrUsername = command.EmailOrUsername.Trim().ToLowerInvariant(),
            Password = command.Password
        };
    }
}
