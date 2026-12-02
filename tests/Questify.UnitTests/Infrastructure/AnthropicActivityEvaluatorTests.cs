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
    public async Task EvaluateAsync_RetriesTimeoutOnceThenUnavailable()
    {
        var handler = new StubHttpMessageHandler(
            (_, _) => throw new TaskCanceledException("timeout"));

        await Assert.ThrowsAsync<ExternalServiceUnavailableException>(() =>
            CreateEvaluator(handler).EvaluateAsync(Request(), CancellationToken.None));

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
        JsonSerializer.Serialize(new
        {
            content = new[]
            {
                new
                {
                    type = "text",
                    text = JsonSerializer.Serialize(new
                    {
                        recommended_weight = weight,
                        recommended_difficulty = difficulty,
                        justification,
                        confidence
                    })
                }
            },
            stop_reason = "end_turn"
        });

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Queue<(HttpStatusCode StatusCode, string Body)> responses;
        private readonly Func<HttpRequestMessage, CancellationToken, HttpResponseMessage>? responseFactory;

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

        public HttpRequestMessage? LastRequest { get; private set; }
        public string LastRequestBody { get; private set; } = string.Empty;
        public int RequestCount { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            LastRequest = request;
            LastRequestBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            RequestCount++;
            if (responseFactory is not null)
                return responseFactory(request, cancellationToken);
            var response = responses.Count > 1 ? responses.Dequeue() : responses.Peek();
            return new HttpResponseMessage(response.StatusCode)
            {
                Content = new StringContent(response.Body, Encoding.UTF8, "application/json")
            };
        }
    }
}
