namespace Questify.API.Contracts.Users;

public sealed class CompletionHistoryRequest
{
    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;

    public string? From { get; init; }

    public string? To { get; init; }

    public Guid? ActivityId { get; init; }
}

public sealed class XpTransactionHistoryRequest
{
    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;

    public string? From { get; init; }

    public string? To { get; init; }
}

public sealed class AgendaRequest
{
    public string? From { get; init; }

    public string? To { get; init; }
}
