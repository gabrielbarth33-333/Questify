using Questify.Application.DTOs;

namespace Questify.Application.Abstractions;

public interface IAgendaQueries
{
    Task<IReadOnlyList<AgendaItem>> ExecuteAsync(
        AgendaQuery query,
        CancellationToken cancellationToken);
}
