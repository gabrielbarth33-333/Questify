using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;

namespace Questify.Infrastructure.AI;

public sealed class AnthropicActivityEvaluator : IActivityEvaluator
{
    private const string AnthropicVersion = "2023-06-01";
    private readonly HttpClient httpClient;
    private readonly AiOptions options;

    public AnthropicActivityEvaluator(HttpClient httpClient, AiOptions options)
    {
        this.httpClient = httpClient;
        this.options = options;
    }

    public async Task<ActivityEvaluationResult> EvaluateAsync(
        ActivityEvaluationRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var body = CreateRequestBody(request);
        return await EvaluateWithRetryAsync(body, cancellationToken);
    }

    private object CreateRequestBody(ActivityEvaluationRequest request)
    {
        return new
        {
            model = options.Model,
            max_tokens = options.MaxTokens,
            system = "Avalie somente peso e dificuldade da atividade. Responda em português do Brasil no formato estruturado solicitado.",
            messages = new[] { new { role = "user", content = JsonSerializer.Serialize(CreateInput(request)) } },
            output_config = CreateOutputConfig()
        };
    }

    private static object CreateInput(ActivityEvaluationRequest request) => new
    {
        title = request.Title,
        description = request.Description,
        category = request.Category.ToString(),
        estimated_duration_minutes = request.EstimatedDurationMinutes,
        requested_weight = request.RequestedWeight,
        requested_difficulty = request.RequestedDifficulty
    };

    private static object CreateOutputConfig() => new
    {
        format = new
        {
            type = "json_schema",
            schema = new
            {
                type = "object",
                properties = new
                {
                    recommended_weight = new { type = "integer" },
                    recommended_difficulty = new { type = "integer" },
                    justification = new { type = "string" },
                    confidence = new { type = "number" }
                },
                required = new[] { "recommended_weight", "recommended_difficulty", "justification" },
                additionalProperties = false
            }
        }
    };

    private async Task<ActivityEvaluationResult> EvaluateWithRetryAsync(
        object body,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await SendAndParseAsync(body, attempt, cancellationToken);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && attempt < options.MaxRetries)
            {
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw Unavailable("Anthropic evaluation request timed out.");
            }
            catch (HttpRequestException) when (attempt < options.MaxRetries)
            {
            }
            catch (HttpRequestException)
            {
                throw Unavailable("Anthropic evaluation request failed.");
            }
        }
    }

    private async Task<ActivityEvaluationResult> SendAndParseAsync(
        object body,
        int attempt,
        CancellationToken cancellationToken)
        {
            using var content = JsonContent.Create(body);
            using var response = await SendAsync(content, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                if (ShouldRetry(response.StatusCode, attempt))
                    throw new HttpRequestException("Transient Anthropic response.");
                throw Unavailable("Anthropic evaluation request failed.");
            }
            var responseJson = await response.Content.ReadAsStringAsync(cancellationToken);
            try
            {
                return AnthropicResponseParser.Parse(responseJson, options.Model);
            }
            catch (JsonException) when (attempt < options.MaxRetries)
            {
                throw new HttpRequestException("Transient invalid Anthropic response.");
            }
            catch (FormatException) when (attempt < options.MaxRetries)
            {
                throw new HttpRequestException("Transient invalid Anthropic response.");
            }
            catch (JsonException)
            {
                throw Unavailable("Anthropic evaluation response was invalid.");
            }
            catch (FormatException)
            {
                throw Unavailable("Anthropic evaluation response was invalid.");
            }
        }

    private async Task<HttpResponseMessage> SendAsync(
        JsonContent content,
        CancellationToken cancellationToken)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/messages")
        {
            Content = content
        };
        request.Headers.TryAddWithoutValidation("x-api-key", options.ApiKey);
        request.Headers.TryAddWithoutValidation("anthropic-version", AnthropicVersion);
        return await httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            timeoutSource.Token);
    }

    private bool ShouldRetry(HttpStatusCode statusCode, int attempt) =>
        attempt < options.MaxRetries
        && (statusCode == HttpStatusCode.TooManyRequests || (int)statusCode >= 500);

    private static ExternalServiceUnavailableException Unavailable(string message) =>
        new("ai_evaluation_unavailable", message);
}
