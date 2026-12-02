using System.Text.Json;
using Questify.Application.DTOs;

namespace Questify.Infrastructure.AI;

public sealed class AnthropicResponseParser
{
    public static ActivityEvaluationResult Parse(
        string responseJson,
        string modelId,
        string criteriaVersion = "v1")
    {
        if (string.IsNullOrWhiteSpace(modelId) || !string.Equals(criteriaVersion, "v1", StringComparison.Ordinal))
            throw new FormatException("Anthropic evaluation metadata is invalid.");
        using var response = JsonDocument.Parse(responseJson);
        var text = ExtractText(response.RootElement);
        var payload = JsonDocument.Parse(text);
        using (payload)
        {
            return BuildResult(payload.RootElement, modelId, criteriaVersion);
        }
    }

    private static string ExtractText(JsonElement root)
    {
        if (!TryGetContent(root, out var content))
            throw new FormatException("Anthropic response content is missing.");
        if (!root.TryGetProperty("stop_reason", out var stopReason)
            || stopReason.ValueKind != JsonValueKind.String
            || stopReason.GetString() is not "end_turn")
            throw new FormatException("Anthropic response was refused or truncated.");
        foreach (var block in content.EnumerateArray())
            if (TryGetTextBlock(block, out var text))
                return text;
        throw new FormatException("Anthropic response text content is missing.");
    }

    private static bool TryGetContent(JsonElement root, out JsonElement content)
    {
        content = default;
        return root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty("content", out content)
            && content.ValueKind == JsonValueKind.Array
            && content.GetArrayLength() > 0;
    }

    private static bool TryGetTextBlock(JsonElement block, out string text)
    {
        text = string.Empty;
        if (block.ValueKind != JsonValueKind.Object
            || !block.TryGetProperty("type", out var type)
            || type.ValueKind != JsonValueKind.String
            || type.GetString() != "text"
            || !block.TryGetProperty("text", out var element)
            || element.ValueKind != JsonValueKind.String)
            return false;
        text = element.GetString()!;
        return true;
    }

    private static ActivityEvaluationResult BuildResult(
        JsonElement value,
        string modelId,
        string criteriaVersion)
    {
        ValidateObject(value);
        var weight = RequiredInteger(value, "recommended_weight");
        var difficulty = RequiredInteger(value, "recommended_difficulty");
        var justification = RequiredJustification(value);
        var confidence = RequiredConfidence(value);
        return new ActivityEvaluationResult(
            weight, difficulty, justification, confidence, "Anthropic", modelId, criteriaVersion);
    }

    private static void ValidateObject(JsonElement value)
    {
        var allowed = new HashSet<string>(StringComparer.Ordinal)
            { "recommended_weight", "recommended_difficulty", "justification", "confidence" };
        if (value.ValueKind != JsonValueKind.Object
            || value.EnumerateObject().Any(property => !allowed.Contains(property.Name)))
            throw new FormatException("Anthropic evaluation contains unknown fields.");
    }

    private static int RequiredInteger(JsonElement value, string name)
    {
        if (!value.TryGetProperty(name, out var element)
            || !element.TryGetInt32(out var result)
            || result is < 1 or > 5)
            throw new FormatException("Anthropic evaluation values are invalid.");
        return result;
    }

    private static string RequiredJustification(JsonElement value)
    {
        if (!value.TryGetProperty("justification", out var element)
            || element.ValueKind != JsonValueKind.String)
            throw new FormatException("Anthropic evaluation values are invalid.");
        var result = new string(element.GetString()!.Where(character => !char.IsControl(character)).ToArray()).Trim();
        if (result.Length == 0)
            throw new FormatException("Anthropic justification is empty.");
        return result.Length > 500 ? result[..500] : result;
    }

    private static decimal? RequiredConfidence(JsonElement value)
    {
        if (!value.TryGetProperty("confidence", out var element)
            || element.ValueKind != JsonValueKind.Number
            || !element.TryGetDecimal(out var confidence))
            throw new FormatException("Anthropic confidence is required and must be numeric.");
        return confidence is >= 0 and <= 1 ? confidence : null;
    }
}
