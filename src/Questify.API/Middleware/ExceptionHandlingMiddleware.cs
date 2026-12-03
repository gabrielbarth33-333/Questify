using System.Text.Json;
using Questify.Application.Exceptions;
using Questify.Domain.Exceptions;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;

namespace Questify.API.Middleware;

public sealed class ExceptionHandlingMiddleware
{
    private const string ProblemJsonContentType = "application/problem+json";
    private const string TraceIdItemKey = "traceId";
    private const string AiEvaluationUnavailableCode = "ai_evaluation_unavailable";
    private static readonly Action<ILogger, string, Exception?> LogUnhandledAfterResponseStartedCore =
        LoggerMessage.Define<string>(
            LogLevel.Error,
            new EventId(1, nameof(LogUnhandledAfterResponseStarted)),
            "Unhandled exception after response started for traceId {TraceId}.");
    private static readonly Action<ILogger, string, Exception?> LogUnhandledExceptionCore =
        LoggerMessage.Define<string>(
            LogLevel.Error,
            new EventId(2, nameof(LogUnhandledException)),
            "Unhandled exception for traceId {TraceId}.");
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly RequestDelegate _next;

    public ExceptionHandlingMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "API middleware must convert unhandled exceptions into RFC 9457 error responses.")]
    public async Task InvokeAsync(HttpContext context, ILogger<ExceptionHandlingMiddleware> logger)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(logger);

        try
        {
            await _next(context);
        }
        catch (Exception exception)
        {
            if (context.Response.HasStarted)
            {
                LogUnhandledAfterResponseStarted(logger, ResolveTraceId(context));
                throw;
            }

            LogUnhandledException(logger, ResolveTraceId(context));
            await WriteProblemDetailsAsync(context, exception);
        }
    }

    private static void LogUnhandledAfterResponseStarted(ILogger logger, string traceId)
    {
        LogUnhandledAfterResponseStartedCore(logger, traceId, null);
    }

    private static void LogUnhandledException(ILogger logger, string traceId)
    {
        LogUnhandledExceptionCore(logger, traceId, null);
    }

    private static async Task WriteProblemDetailsAsync(HttpContext context, Exception exception)
    {
        var problem = MapException(exception);
        var traceId = ResolveTraceId(context);

        var payload = new
        {
            type = $"https://questify.local/errors/{problem.Code}",
            title = problem.Title,
            status = problem.Status,
            detail = problem.Detail,
            code = problem.Code,
            traceId
        };

        context.Response.StatusCode = problem.Status;
        context.Response.ContentType = ProblemJsonContentType;
        if (problem.Code == AiEvaluationUnavailableCode)
        {
            context.Response.Headers["Retry-After"] = "30";
        }

        await JsonSerializer.SerializeAsync(context.Response.Body, payload, JsonOptions);
    }

    private static ProblemMetadata MapException(Exception exception)
    {
        return exception switch
        {
            ValidationException validation => new ProblemMetadata(StatusCodes.Status400BadRequest, validation.Code, "Requisição inválida", validation.Message),
            UnauthorizedException unauthorized => new ProblemMetadata(StatusCodes.Status401Unauthorized, "unauthorized", "Não autorizado", unauthorized.Message),
            ForbiddenException forbidden => new ProblemMetadata(StatusCodes.Status403Forbidden, "forbidden", "Acesso negado", forbidden.Message),
            NotFoundException notFound => new ProblemMetadata(StatusCodes.Status404NotFound, "not_found", "Recurso não encontrado", notFound.Message),
            ConflictException conflict when IsUnprocessableConflict(conflict.Code) =>
                new ProblemMetadata(StatusCodes.Status422UnprocessableEntity, conflict.Code, "Regra de negócio violada", conflict.Message),
            ConflictException conflict => new ProblemMetadata(StatusCodes.Status409Conflict, conflict.Code, "Conflito", conflict.Message),
            DomainException domain when domain.Code == "invalid_occurrence_interval" =>
                new ProblemMetadata(StatusCodes.Status400BadRequest, domain.Code, "Requisição inválida", domain.Message),
            DomainException domain when domain.Code is "invitation_not_pending" or "invitation_expired" =>
                new ProblemMetadata(StatusCodes.Status422UnprocessableEntity, domain.Code, "Regra de domínio violada", domain.Message),
            DomainException domain => new ProblemMetadata(StatusCodes.Status422UnprocessableEntity, domain.Code, "Regra de domínio violada", domain.Message),
            ExternalServiceUnavailableException externalServiceUnavailable when externalServiceUnavailable.Code == AiEvaluationUnavailableCode =>
                new ProblemMetadata(
                    StatusCodes.Status503ServiceUnavailable,
                    externalServiceUnavailable.Code,
                    "Serviço indisponível",
                    "O avaliador de atividades está indisponível."),
            ExternalServiceUnavailableException externalServiceUnavailable =>
                new ProblemMetadata(StatusCodes.Status503ServiceUnavailable, externalServiceUnavailable.Code, "Serviço indisponível", externalServiceUnavailable.Message),
            _ => CreateUnknownProblem()
        };
    }

    private static string ResolveTraceId(HttpContext context)
    {
        if (context.Items.TryGetValue(TraceIdItemKey, out var value)
            && value is string traceId
            && !string.IsNullOrWhiteSpace(traceId))
        {
            return traceId;
        }

        return context.TraceIdentifier;
    }

    private static bool IsUnprocessableConflict(string code) =>
        code is "activity_limit_reached"
            or "group_limit_reached"
            or "group_full"
            or "leader_cannot_leave"
            or "cannot_remove_leader"
            or "invitation_not_pending"
            or "invitation_expired";

    private static ProblemMetadata CreateUnknownProblem()
    {
        return new ProblemMetadata(
            StatusCodes.Status500InternalServerError,
            "internal_error",
            "Erro interno do servidor",
            "Ocorreu um erro interno inesperado. Tente novamente mais tarde.");
    }

    private sealed record ProblemMetadata(int Status, string Code, string Title, string Detail);
}
