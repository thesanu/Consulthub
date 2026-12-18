using System.Text;
using System.Text.Json;

namespace ConsultHub.Logic.Ai;

/// <summary>Parses OpenAI Chat Completions (streaming and not) and Embeddings responses.</summary>
public static class OpenAiParser
{
    public static ModelChunk? ParseEvent(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (root.TryGetProperty("error", out var error))
                return new ErrorChunk(error.ValueKind == JsonValueKind.Object && error.TryGetProperty("message", out var m)
                    ? m.GetString() ?? "The AI provider reported an error." : "The AI provider reported an error.");

            if (root.TryGetProperty("usage", out var usage) && usage.ValueKind == JsonValueKind.Object)
                return new UsageChunk(Int(usage, "prompt_tokens"), Int(usage, "completion_tokens"));

            if (root.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0)
            {
                var first = choices[0];
                if (first.TryGetProperty("delta", out var delta)
                    && delta.TryGetProperty("content", out var content)
                    && content.ValueKind == JsonValueKind.String)
                {
                    var text = content.GetString();
                    if (!string.IsNullOrEmpty(text)) return new TextChunk(text);
                }
            }
            return null;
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
        if (root.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0
            && choices[0].TryGetProperty("message", out var message)
            && message.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.String)
            text.Append(content.GetString());

        var usage = root.TryGetProperty("usage", out var u) ? u : default;
        return new Completion(text.ToString(),
            usage.ValueKind == JsonValueKind.Object ? Int(usage, "prompt_tokens") ?? 0 : 0,
            usage.ValueKind == JsonValueKind.Object ? Int(usage, "completion_tokens") ?? 0 : 0);
    }

    /// <summary>Embeddings response: data[i].embedding, in request order.</summary>
    public static IReadOnlyList<float[]> ParseEmbeddings(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var result = new List<(int Index, float[] Vector)>();
        foreach (var item in doc.RootElement.GetProperty("data").EnumerateArray())
        {
            var vector = item.GetProperty("embedding").EnumerateArray().Select(v => v.GetSingle()).ToArray();
            result.Add((item.TryGetProperty("index", out var i) ? i.GetInt32() : result.Count, vector));
        }
        return result.OrderBy(r => r.Index).Select(r => r.Vector).ToList();
    }

    private static int? Int(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : null;
}
