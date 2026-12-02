using Microsoft.Extensions.Configuration;

namespace Questify.Infrastructure.AI;

public sealed class AiOptions
{
    public string Provider { get; set; } = "Fake";
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "claude-sonnet-5-5";
#pragma warning disable CA1056
    public string BaseUrl { get; set; } = "https://api.anthropic.com";
#pragma warning restore CA1056
    public int TimeoutSeconds { get; set; } = 15;
    public int MaxRetries { get; set; } = 1;
    public int MaxTokens { get; set; } = 500;

    public static AiOptions FromConfiguration(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var options = new AiOptions();
        configuration.GetSection("Ai").Bind(options);
        options.Validate();
        return options;
    }

    public void Validate()
    {
        ValidateProvider();
        ValidateUrl();
        ValidateLimits();
        ValidateAnthropicSettings();
    }

    private void ValidateProvider()
    {
        if (!string.Equals(Provider, "Fake", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(Provider, "Anthropic", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Ai:Provider must be Fake or Anthropic.");
    }

    private void ValidateUrl()
    {
        if (!Uri.TryCreate(BaseUrl, UriKind.Absolute, out var baseUri)
            || (baseUri.Scheme != Uri.UriSchemeHttp && baseUri.Scheme != Uri.UriSchemeHttps))
            throw new InvalidOperationException("Ai:BaseUrl must be an absolute HTTP or HTTPS URL.");
    }

    private void ValidateLimits()
    {
        if (TimeoutSeconds is < 1 or > 300)
            throw new InvalidOperationException("Ai:TimeoutSeconds must be between 1 and 300.");
        if (MaxRetries is < 0 or > 1)
            throw new InvalidOperationException("Ai:MaxRetries must be 0 or 1.");
        if (MaxTokens is < 1 or > 8192)
            throw new InvalidOperationException("Ai:MaxTokens must be between 1 and 8192.");
    }

    private void ValidateAnthropicSettings()
    {
        if (!string.Equals(Provider, "Anthropic", StringComparison.OrdinalIgnoreCase))
            return;
        if (string.IsNullOrWhiteSpace(ApiKey))
            throw new InvalidOperationException("Ai:ApiKey is required when Ai:Provider is Anthropic.");
        if (string.IsNullOrWhiteSpace(Model))
            throw new InvalidOperationException("Ai:Model is required when Ai:Provider is Anthropic.");
    }
}
