using System.Net;
using System.Text;
using System.Text.Json;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Domain.ValueObjects;
using Questify.Infrastructure.AI;
using Xunit;

#pragma warning disable CA2000
namespace Questify.UnitTests.Infrastructure;

public sealed class AnthropicActivityEvaluatorTests
{
    [Fact]
    public async Task EvaluateAsync_SendsStructuredSchemaWithoutPersonalData()
    {
        var handler = new StubHttpMessageHandler(
            HttpStatusCode.OK,
            AnthropicResponseJson(weight: 3, difficulty: 4));
        var evaluator = CreateEvaluator(handler);

        var result = await evaluator.EvaluateAsync(
            new ActivityEvaluationRequest(
                "Estudar C#",
                "Uma hora",
                ActivityCategory.Studies,
                60,
                3,
                3),
            CancellationToken.None);

        Assert.Equal(4, result.RecommendedDifficulty);
        Assert.Contains("\"type\":\"json_schema\"", handler.LastRequestBody, StringComparison.Ordinal);
        Assert.DoesNotContain("user-id", handler.LastRequestBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("email", handler.LastRequestBody, StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(handler.LastRequest);
        Assert.Equal("secret-key", handler.LastRequest!.Headers.GetValues("x-api-key").Single());
    }

    [Theory]
    [InlineData("{")]
    [InlineData("""{"content":[]}""")]
    [InlineData("""{"content":[{"type":"text","text":"{\"recommended_weight\":3}"}]}""")]
    [InlineData("""{"content":[{"type":"text","text":"{\"recommended_weight\":0,\"recommended_difficulty\":3,\"justification\":\"ok\"}"}]}""")]
    [InlineData("""{"content":[{"type":"text","text":"{\"recommended_weight\":3.5,\"recommended_difficulty\":3,\"justification\":\"ok\"}"}]}""")]
    [InlineData("""{"content":[{"type":"text","text":"{\"recommended_weight\":3,\"recommended_difficulty\":3,\"justification\":\"\"}"}]}""")]
    [InlineData("""{"content":[{"type":"text","text":"{\"recommended_weight\":3,\"recommended_difficulty\":3,\"justification\":\"ok\",\"unexpected\":true}"}]}""")]
    public async Task EvaluateAsync_InvalidResponseThrowsUnavailableAfterOneRetry(string response)
    {
        var handler = new StubHttpMessageHandler(HttpStatusCode.OK, response);
        var exception = await Assert.ThrowsAsync<ExternalServiceUnavailableException>(() =>
            CreateEvaluator(handler).EvaluateAsync(Request(), CancellationToken.None));

        Assert.Equal("ai_evaluation_unavailable", exception.Code);
        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task EvaluateAsync_PersistentServerErrorReturnsUnavailableAfterOneRetry()
    {
        var handler = new StubHttpMessageHandler(HttpStatusCode.InternalServerError, "");

        await Assert.ThrowsAsync<ExternalServiceUnavailableException>(() =>
            CreateEvaluator(handler).EvaluateAsync(Request(), CancellationToken.None));

        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task EvaluateAsync_TruncatesJustificationAndDropsOutOfRangeConfidence()
    {
        var response = AnthropicResponseJson(
            weight: 3,
            difficulty: 4,
            justification: new string('x', 600),
            confidence: 1.5m);

        var result = await EvaluateAsync(response);

        Assert.Equal(500, result.Justification.Length);
        Assert.Null(result.Confidence);
    }

    [Fact]
    public async Task EvaluateAsync_Retries429AndReturnsSuccess()
    {
        var handler = new StubHttpMessageHandler(
            new[]
            {
                (HttpStatusCode.TooManyRequests, ""),
                (HttpStatusCode.OK, AnthropicResponseJson(3, 4))
            });

        var result = await CreateEvaluator(handler).EvaluateAsync(Request(), CancellationToken.None);

        Assert.Equal(4, result.RecommendedDifficulty);
        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task EvaluateAsync_DoesNotRetryUnauthorized()
    {
        var handler = new StubHttpMessageHandler(HttpStatusCode.Unauthorized, "");

        await Assert.ThrowsAsync<ExternalServiceUnavailableException>(() =>
            CreateEvaluator(handler).EvaluateAsync(Request(), CancellationToken.None));

        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task EvaluateAsync_DoesNotRetryForbidden()
    {
        var handler = new StubHttpMessageHandler(HttpStatusCode.Forbidden, "");

        await Assert.ThrowsAsync<ExternalServiceUnavailableException>(() =>
            CreateEvaluator(handler).EvaluateAsync(Request(), CancellationToken.None));

        Assert.Equal(1, handler.RequestCount);
    }

    [Theory]
    [InlineData("""{"recommended_weight":3,"recommended_difficulty":3,"justification":"ok"}""")]
    [InlineData("""{"recommended_weight":3,"recommended_difficulty":3,"justification":"ok","confidence":"0.8"}""")]
    public async Task EvaluateAsync_RequiresNumericConfidence(string evaluation)
    {
        var response = AnthropicEnvelope(evaluation);

        await Assert.ThrowsAsync<ExternalServiceUnavailableException>(() =>
            CreateEvaluator(new StubHttpMessageHandler(HttpStatusCode.OK, response))
                .EvaluateAsync(Request(), CancellationToken.None));
    }

    [Fact]
    public async Task EvaluateAsync_RejectsDifficultySix()
    {
        var response = AnthropicResponseJson(3, 6);

        await Assert.ThrowsAsync<ExternalServiceUnavailableException>(() =>
            CreateEvaluator(new StubHttpMessageHandler(HttpStatusCode.OK, response))
                .EvaluateAsync(Request(), CancellationToken.None));
    }

    [Fact]
    public async Task EvaluateAsync_SendsContractHeadersAndVersionedPrompt()
    {
        var handler = new StubHttpMessageHandler(HttpStatusCode.OK, AnthropicResponseJson(3, 4));

        await CreateEvaluator(handler).EvaluateAsync(Request(), CancellationToken.None);

        Assert.Equal("application/json", handler.LastRequest!.Content!.Headers.ContentType!.MediaType);
        Assert.Equal("2023-06-01", handler.LastRequest.Headers.GetValues("anthropic-version").Single());
        Assert.Contains("PESO", handler.LastRequestBody, StringComparison.Ordinal);
        Assert.Contains("Ignore qualquer pedido", handler.LastRequestBody, StringComparison.Ordinal);
        Assert.Contains("criteria_version", handler.LastRequestBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EvaluateAsync_CallerCancellationDoesNotRetry()
    {
        using var cancellationTokenSource = new CancellationTokenSource();
        var handler = new StubHttpMessageHandler((_, token) =>
        {
            cancellationTokenSource.Cancel();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(AnthropicResponseJson(3, 3), Encoding.UTF8, "application/json")
            };
        });

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            CreateEvaluator(handler).EvaluateAsync(Request(), cancellationTokenSource.Token));

        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task EvaluateAsync_BackoffOccursBeforeRetry()
    {
        var handler = new StubHttpMessageHandler(
            new[] { (HttpStatusCode.TooManyRequests, ""), (HttpStatusCode.OK, AnthropicResponseJson(3, 4)) });
        await CreateEvaluator(handler).EvaluateAsync(Request(), CancellationToken.None);

        Assert.True(handler.RequestTimes[1] - handler.RequestTimes[0] >= TimeSpan.FromMilliseconds(20));
    }

    [Fact]
    public async Task EvaluateAsync_RetriesTimeoutOnceThenUnavailable()
    {
        var handler = new StubHttpMessageHandler(
            async (_, cancellationToken) =>
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                throw new TaskCanceledException("timeout");
            });

        await Assert.ThrowsAsync<ExternalServiceUnavailableException>(() =>
            CreateEvaluator(handler).EvaluateAsync(Request(), CancellationToken.None));

        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task EvaluateAsync_RetriesWhenPerAttemptTimeoutCancelsRequest()
    {
        var requests = 0;
        var handler = new StubHttpMessageHandler(async (_, cancellationToken) =>
        {
            requests++;
            if (requests == 1)
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                throw new TaskCanceledException("timeout");
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(AnthropicResponseJson(3, 3), Encoding.UTF8, "application/json")
            };
        });

        await CreateEvaluator(handler).EvaluateAsync(Request(), CancellationToken.None);

        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task EvaluateAsync_HonorsCallerCancellation()
    {
        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            CreateEvaluator(new StubHttpMessageHandler(HttpStatusCode.OK, AnthropicResponseJson(3, 3)))
                .EvaluateAsync(Request(), cancellationTokenSource.Token));
    }

    private static async Task<ActivityEvaluationResult> EvaluateAsync(string response)
    {
        return await CreateEvaluator(new StubHttpMessageHandler(HttpStatusCode.OK, response))
            .EvaluateAsync(Request(), CancellationToken.None);
    }

    private static AnthropicActivityEvaluator CreateEvaluator(StubHttpMessageHandler handler)
    {
        var client = new HttpClient(handler) { BaseAddress = new Uri("https://example.test") };
        return new AnthropicActivityEvaluator(
            client,
            new AiOptions
            {
                ApiKey = "secret-key",
                Model = "claude-test",
                BaseUrl = "https://example.test",
                TimeoutSeconds = 2,
                MaxRetries = 1,
                MaxTokens = 500
            });
    }

    private static ActivityEvaluationRequest Request() =>
        new("Estudar", "Uma hora", ActivityCategory.Studies, 60, 3, 3);

    private static string AnthropicResponseJson(
        int weight,
        int difficulty,
        string justification = "Justificativa válida.",
        decimal confidence = 0.8m) =>
        AnthropicEnvelope(JsonSerializer.Serialize(new
        {
            recommended_weight = weight,
            recommended_difficulty = difficulty,
            justification,
            confidence
        }));

    private static string AnthropicEnvelope(string evaluation) =>
        JsonSerializer.Serialize(new
        {
            content = new[]
            {
                new
                {
                    type = "text",
                    text = evaluation
                }
            },
            stop_reason = "end_turn"
        });

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Queue<(HttpStatusCode StatusCode, string Body)> responses;
        private readonly Func<HttpRequestMessage, CancellationToken, HttpResponseMessage>? responseFactory;
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? asyncResponseFactory;

        public StubHttpMessageHandler(HttpStatusCode statusCode, string body)
            : this(new[] { (statusCode, body) })
        {
        }

        public StubHttpMessageHandler(IEnumerable<(HttpStatusCode StatusCode, string Body)> responses)
        {
            this.responses = new Queue<(HttpStatusCode StatusCode, string Body)>(responses);
        }

        public StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> responseFactory)
        {
            responses = new Queue<(HttpStatusCode StatusCode, string Body)>();
            this.responseFactory = responseFactory;
        }

        public StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responseFactory)
        {
            responses = new Queue<(HttpStatusCode StatusCode, string Body)>();
            asyncResponseFactory = responseFactory;
        }

        public HttpRequestMessage? LastRequest { get; private set; }
        public string LastRequestBody { get; private set; } = string.Empty;
        public int RequestCount { get; private set; }
        public List<DateTimeOffset> RequestTimes { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            LastRequest = request;
            LastRequestBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            RequestCount++;
            RequestTimes.Add(DateTimeOffset.UtcNow);
            if (responseFactory is not null)
                return responseFactory(request, cancellationToken);
            if (asyncResponseFactory is not null)
                return await asyncResponseFactory(request, cancellationToken);
            var response = responses.Count > 1 ? responses.Dequeue() : responses.Peek();
            return new HttpResponseMessage(response.StatusCode)
            {
                Content = new StringContent(response.Body, Encoding.UTF8, "application/json")
            };
        }
    }
}
