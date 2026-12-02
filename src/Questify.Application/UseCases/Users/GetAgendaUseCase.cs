using System.Diagnostics.CodeAnalysis;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Domain.Interfaces;
using Questify.Domain.Services;

namespace Questify.Application.UseCases.Users;

[
    SuppressMessage(
        "Major Code Smell",
        "S107:Methods should not have too many parameters",
        Justification = "The use case owns authentication, user-local time, validation, and projection dependencies.")
]
public sealed class GetAgendaUseCase(
    ICurrentUser currentUser,
    IUserRepository userRepository,
    IAgendaQueries agendaQueries,
    TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<AgendaItem>> ExecuteAsync(
        AgendaQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        EnsureAuthenticated();

        var user = await userRepository.FindByIdAsync(
                currentUser.UserId,
                cancellationToken)
            ?? throw new NotFoundException("user_not_found", "Usuário não encontrado.");
        var today = LocalDateCalculator.GetDate(timeProvider, user.TimeZoneId);
        var from = query.From ?? today;
        var to = query.To ?? today.AddDays(6);
        ValidateRange(from, to);

        return await agendaQueries.ExecuteAsync(
            new AgendaQuery(from, to),
            cancellationToken);
    }

    private void EnsureAuthenticated()
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId == Guid.Empty)
        {
            throw new UnauthorizedException(
                "unauthorized",
                "Autenticação obrigatória.");
        }
    }

    private static void ValidateRange(DateOnly from, DateOnly to)
    {
        if (from > to)
        {
            throw new ValidationException(
                "invalid_date_range",
                "A data inicial não pode ser posterior à data final.");
        }

        if (to.DayNumber - from.DayNumber > 31)
        {
            throw new ValidationException(
                "invalid_date_range",
                "O intervalo da agenda não pode exceder 31 dias.");
        }
    }
}
