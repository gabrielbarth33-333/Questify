using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;

namespace Questify.Application.UseCases.Users;

public sealed class GetXpTransactionHistoryUseCase(
    ICurrentUser currentUser,
    IXpTransactionQueries xpTransactionQueries)
{
    public Task<PagedResult<XpTransactionHistoryItem>> ExecuteAsync(
        XpTransactionHistoryFilter filter,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        EnsureAuthenticated();
        ValidateFilter(filter.Page, filter.From, filter.To);

        return xpTransactionQueries.ExecuteAsync(
            filter with { UserId = currentUser.UserId },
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

    private static void ValidateFilter(PageRequest page, DateOnly? from, DateOnly? to)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (page.Page < 1 || page.PageSize < 1)
        {
            throw new ValidationException(
                "invalid_pagination",
                "A página e o tamanho da página devem ser maiores que zero.");
        }

        if (from is { } start && to is { } end && start > end)
        {
            throw new ValidationException(
                "invalid_date_range",
                "A data inicial não pode ser posterior à data final.");
        }
    }
}
