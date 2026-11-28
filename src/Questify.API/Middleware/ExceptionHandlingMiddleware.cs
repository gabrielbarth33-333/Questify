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
    private static readonly Action<ILogger, string, Exception?> LogUnhandledAfterResponseStarted =
        LoggerMessage.Define<string>(
            LogLevel.Error,
            new EventId(1, nameof(LogUnhandledAfterResponseStarted)),
            "Unhandled exception after response started for traceId {TraceId}.");
    private static readonly Action<ILogger, string, Exception?> LogUnhandledException =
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
                LogUnhandledAfterResponseStarted(logger, ResolveTraceId(context), exception);
                throw;
            }

            LogUnhandledException(logger, ResolveTraceId(context), exception);
            await WriteProblemDetailsAsync(context, exception);
        }
    }

    private static async Task WriteProblemDetailsAsync(HttpContext context, Exception exception)
    {
        var (status, code) = MapException(exception);
        var traceId = ResolveTraceId(context);

        var payload = new
        {
            type = $"https://httpstatuses.io/{status}",
            title = GetTitle(status),
            status,
            detail = exception.Message,
            code,
            traceId
        };

        context.Response.StatusCode = status;
        context.Response.ContentType = ProblemJsonContentType;

        await JsonSerializer.SerializeAsync(context.Response.Body, payload, JsonOptions);
    }

    private static (int Status, string Code) MapException(Exception exception)
    {
        return exception switch
        {
            ValidationException => (StatusCodes.Status400BadRequest, "validation_error"),
            UnauthorizedException => (StatusCodes.Status401Unauthorized, "unauthorized"),
            ForbiddenException => (StatusCodes.Status403Forbidden, "forbidden"),
            NotFoundException => (StatusCodes.Status404NotFound, "not_found"),
            ConflictException conflict => (StatusCodes.Status409Conflict, conflict.Code),
            DomainException domain => (StatusCodes.Status422UnprocessableEntity, domain.Code),
            ExternalServiceUnavailableException => (StatusCodes.Status503ServiceUnavailable, "ai_evaluation_unavailable"),
            _ => (StatusCodes.Status500InternalServerError, "internal_error")
        };
    }

    private static string GetTitle(int statusCode)
    {
        return statusCode switch
        {
            StatusCodes.Status400BadRequest => "Bad Request",
            StatusCodes.Status401Unauthorized => "Unauthorized",
            StatusCodes.Status403Forbidden => "Forbidden",
            StatusCodes.Status404NotFound => "Not Found",
            StatusCodes.Status409Conflict => "Conflict",
            StatusCodes.Status422UnprocessableEntity => "Unprocessable Entity",
            StatusCodes.Status503ServiceUnavailable => "Service Unavailable",
            _ => "Internal Server Error"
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
}
