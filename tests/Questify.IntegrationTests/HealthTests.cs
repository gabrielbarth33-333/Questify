using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Questify.API;
using Questify.API.Middleware;
using Questify.Domain.Exceptions;
using Xunit;

namespace Questify.IntegrationTests;

public sealed class HealthTests : IClassFixture<QuestifyApiFactory>
{
    private readonly QuestifyApiFactory _factory;

    public HealthTests(QuestifyApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task GetHealth_ReturnsOk()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync(new Uri("/health", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task DomainException_MapsTo422_WithCodeAndTraceId()
    {
        var middleware = new ExceptionHandlingMiddleware(
            static _ => throw new DomainException("domain_rule_broken", "Domain rule was violated."));
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        context.TraceIdentifier = "trace-test-001";

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status422UnprocessableEntity, context.Response.StatusCode);
        Assert.Equal("application/problem+json", context.Response.ContentType);

        context.Response.Body.Position = 0;
        var payload = await JsonDocument.ParseAsync(context.Response.Body);

        Assert.Equal("domain_rule_broken", payload.RootElement.GetProperty("code").GetString());
        Assert.Equal("trace-test-001", payload.RootElement.GetProperty("traceId").GetString());
    }
}

public sealed class QuestifyApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Test");
    }
}
