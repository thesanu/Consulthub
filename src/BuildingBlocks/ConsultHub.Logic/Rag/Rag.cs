namespace ConsultHub.Logic.Rag;

public static class Chunker
{
    /// <summary>Splits text into overlapping chunks, preferring paragraph and sentence boundaries.</summary>
    public static IReadOnlyList<string> Split(string text, int maxChars = 900, int overlap = 120)
    {
        var clean = (text ?? "").Replace("\r\n", "\n").Trim();
        if (clean.Length == 0) return [];
        if (clean.Length <= maxChars) return [clean];

        var chunks = new List<string>();
        var start = 0;
        while (start < clean.Length)
        {
            var end = Math.Min(clean.Length, start + maxChars);
            if (end < clean.Length)
            {
                var window = clean[start..end];
                var cut = Math.Max(window.LastIndexOf("\n\n", StringComparison.Ordinal), window.LastIndexOf(". ", StringComparison.Ordinal));
                if (cut > maxChars / 2) end = start + cut + 1;
            }
            var piece = clean[start..end].Trim();
            if (piece.Length > 0) chunks.Add(piece);
            if (end >= clean.Length) break;
            start = Math.Max(end - overlap, start + 1);
        }
        return chunks;
    }
}

public static class VectorMath
{
    public static double Cosine(IReadOnlyList<float> a, IReadOnlyList<float> b)
    {
        if (a.Count == 0 || a.Count != b.Count) return 0;
        double dot = 0, na = 0, nb = 0;
        for (var i = 0; i < a.Count; i++) { dot += a[i] * b[i]; na += a[i] * a[i]; nb += b[i] * b[i]; }
        return na == 0 || nb == 0 ? 0 : dot / (Math.Sqrt(na) * Math.Sqrt(nb));
    }

    public sealed record Scored<T>(T Item, double Score);

    public static IReadOnlyList<Scored<T>> TopK<T>(float[] query, IEnumerable<(T Item, float[] Vector)> candidates, int k, double minScore) =>
        candidates.Select(c => new Scored<T>(c.Item, Cosine(query, c.Vector)))
            .Where(s => s.Score >= minScore)
            .OrderByDescending(s => s.Score)
            .Take(k)
            .ToList();

    /// <summary>Compact storage format for an embedding (base64 of little-endian floats).</summary>
    public static string Encode(float[] vector)
    {
        var bytes = new byte[vector.Length * sizeof(float)];
        Buffer.BlockCopy(vector, 0, bytes, 0, bytes.Length);
        return Convert.ToBase64String(bytes);
    }

    public static float[] Decode(string encoded)
    {
        var bytes = Convert.FromBase64String(encoded);
        var vector = new float[bytes.Length / sizeof(float)];
        Buffer.BlockCopy(bytes, 0, vector, 0, bytes.Length);
        return vector;
    }
}

/// <summary>Fallback search when no embedding provider is configured: share of query words that appear in the text.</summary>
public static class KeywordScorer
{
    private static readonly HashSet<string> Stop = new(StringComparer.OrdinalIgnoreCase)
    { "the", "a", "an", "and", "or", "of", "to", "in", "for", "on", "is", "are", "i", "me", "my", "what", "how", "do", "can", "should", "with", "it", "be", "at", "as", "this", "that" };

    public static IReadOnlyCollection<string> Tokens(string text) =>
        text.ToLowerInvariant().Split(new[] { ' ', '\n', '\r', '\t', ',', '.', '?', '!', ';', ':', '(', ')', '"', '\'' }, StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length > 2 && !Stop.Contains(w)).Distinct().ToList();

    public static double Score(string query, string text)
    {
        var words = Tokens(query);
        if (words.Count == 0) return 0;
        var haystack = text.ToLowerInvariant();
        return (double)words.Count(haystack.Contains) / words.Count;
    }
}
