using System.Text;
using System.Text.Json;

namespace ConsultHub.Logic.Ai;

public abstract record ModelChunk;
public sealed record TextChunk(string Text) : ModelChunk;
public sealed record UsageChunk(int? InputTokens, int? OutputTokens) : ModelChunk;
public sealed record ErrorChunk(string Message) : ModelChunk;
public sealed record StopChunk : ModelChunk;
/// <summary>Which model actually answered (matters when a fallback provider took over), so usage and cost are recorded correctly.</summary>
public sealed record ModelInfoChunk(string Provider, string Model) : ModelChunk;

public sealed record WebResult(string Title, string Url, string Snippet);

public sealed record Completion(string Text, int InputTokens, int OutputTokens, string? Model = null);

/// <summary>Parses Anthropic Messages API streaming (SSE) and non-streaming responses.</summary>
public static class AnthropicParser
{
    /// <summary>Returns the JSON payload of an SSE "data:" line, or null for any other line.</summary>
    public static string? DataPayload(string line)
    {
        if (!line.StartsWith("data:", StringComparison.Ordinal)) return null;
        var payload = line[5..].Trim();
        return payload.Length == 0 || payload == "[DONE]" ? null : payload;
    }

    public static ModelChunk? ParseEvent(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            switch (root.GetProperty("type").GetString())
            {
                case "content_block_delta":
                    var delta = root.GetProperty("delta");
                    return delta.TryGetProperty("type", out var t) && t.GetString() == "text_delta"
                        ? new TextChunk(delta.GetProperty("text").GetString() ?? "")
                        : null;

                case "message_start":
                    var usage = root.GetProperty("message").GetProperty("usage");
                    return new UsageChunk(Int(usage, "input_tokens"), Int(usage, "output_tokens"));

                case "message_delta":
                    return root.TryGetProperty("usage", out var u)
                        ? new UsageChunk(Int(u, "input_tokens"), Int(u, "output_tokens"))
                        : null;

                case "message_stop":
                    return new StopChunk();

                case "error":
                    var message = root.TryGetProperty("error", out var err) && err.TryGetProperty("message", out var m)
                        ? m.GetString() : "The AI provider reported an error.";
                    return new ErrorChunk(message ?? "The AI provider reported an error.");

                default:
                    return null; // ping, content_block_start/stop, ...
            }
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }

    public static Completion ParseCompletion(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var text = new StringBuilder();
        if (root.TryGetProperty("content", out var content))
            foreach (var block in content.EnumerateArray())
                if (block.TryGetProperty("type", out var t) && t.GetString() == "text")
                    text.Append(block.GetProperty("text").GetString());

        var usage = root.TryGetProperty("usage", out var u) ? u : default;
        return new Completion(text.ToString(),
            usage.ValueKind == JsonValueKind.Object ? Int(usage, "input_tokens") ?? 0 : 0,
            usage.ValueKind == JsonValueKind.Object ? Int(usage, "output_tokens") ?? 0 : 0);
    }

    private static int? Int(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : null;
}

/// <summary>Parses Tavily search and Deepgram transcription responses.</summary>
public static class ToolResponseParser
{
    public static IReadOnlyList<WebResult> ParseTavily(string json, int maxSnippetChars = 500)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("results", out var results)) return [];
            return results.EnumerateArray()
                .Select(r => new WebResult(
                    r.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "",
                    r.TryGetProperty("url", out var u) ? u.GetString() ?? "" : "",
                    Trim(r.TryGetProperty("content", out var c) ? c.GetString() ?? "" : "", maxSnippetChars)))
                .Where(r => r.Url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                .ToList();
        }
        catch (JsonException) { return []; }
    }

    public static string ParseDeepgramTranscript(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var alt = doc.RootElement.GetProperty("results").GetProperty("channels")[0].GetProperty("alternatives")[0];
            return alt.TryGetProperty("transcript", out var t) ? t.GetString()?.Trim() ?? "" : "";
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or ArgumentOutOfRangeException or IndexOutOfRangeException) { return ""; }
    }

    private static string Trim(string text, int max) => text.Length <= max ? text : text[..max].TrimEnd() + "...";
}
