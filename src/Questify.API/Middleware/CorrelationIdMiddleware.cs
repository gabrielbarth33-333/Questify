using System.Diagnostics;

namespace Questify.API.Middleware;

public sealed class CorrelationIdMiddleware
{
    public const string TraceIdHeaderName = "traceId";
    private const string CorrelationIdHeaderName = "X-Correlation-Id";
    private const string ScopeKey = "traceId";
    private const string TraceIdItemKey = "traceId";
    private readonly RequestDelegate _next;

    public CorrelationIdMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, ILogger<CorrelationIdMiddleware> logger)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(logger);

        var traceId = ResolveTraceId(context.Request.Headers);

        context.TraceIdentifier = traceId;
        context.Items[TraceIdItemKey] = traceId;
        context.Response.Headers[TraceIdHeaderName] = traceId;

        using (logger.BeginScope(new Dictionary<string, object>
        {
            [ScopeKey] = traceId
        }))
        {
            await _next(context);
        }
    }

    internal static string ResolveTraceId(IHeaderDictionary headers)
    {
        if (TryGetValidTraceId(headers, TraceIdHeaderName, out var traceId))
        {
            return traceId;
        }

        if (TryGetValidTraceId(headers, CorrelationIdHeaderName, out var correlationTraceId))
        {
            return correlationTraceId;
        }

        return ActivityTraceId.CreateRandom().ToString();
    }

    private static bool TryGetValidTraceId(IHeaderDictionary headers, string headerName, out string traceId)
    {
        var candidate = headers[headerName].ToString();
        if (IsHexTraceId(candidate))
        {
            traceId = candidate;
            return true;
        }

        if (Guid.TryParse(candidate, out var guid))
        {
            traceId = guid.ToString("N");
            return true;
        }

        traceId = string.Empty;
        return false;
    }

    private static bool IsHexTraceId(string candidate)
    {
        if (candidate.Length != 32)
        {
            return false;
        }

        return candidate.All(static character => char.IsAsciiHexDigit(character));
    }
}
