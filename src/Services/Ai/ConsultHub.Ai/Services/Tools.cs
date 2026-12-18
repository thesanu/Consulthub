using System.Net.Http.Headers;
using System.Net.Http.Json;
using ConsultHub.Logic.Ai;
using ConsultHub.Shared.Errors;
using Microsoft.Extensions.Options;

namespace ConsultHub.Ai.Services;

public sealed class VoyageOptions { public string ApiKey { get; set; } = ""; public string Model { get; set; } = "voyage-3"; }
public sealed class TavilyOptions { public string ApiKey { get; set; } = ""; }
public sealed class DeepgramOptions { public string ApiKey { get; set; } = ""; public string Model { get; set; } = "nova-2"; public string Language { get; set; } = "en"; }
public sealed class ElevenLabsOptions { public string ApiKey { get; set; } = ""; public string VoiceId { get; set; } = "21m00Tcm4TlvDq8ikWAM"; public string Model { get; set; } = "eleven_multilingual_v2"; }

// ------------------------------------------------------------------ embeddings (OpenAI preferred, Voyage as an alternative)
public sealed class EmbeddingService(HttpClient http, IOptions<OpenAiOptions> openAi, IOptions<VoyageOptions> voyage, ILogger<EmbeddingService> logger)
{
    public bool Available => !string.IsNullOrWhiteSpace(openAi.Value.ApiKey) || !string.IsNullOrWhiteSpace(voyage.Value.ApiKey);

    public async Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> texts, bool isQuery, CancellationToken ct)
    {
        if (texts.Count == 0) return [];
        if (!Available) throw new AppException(501, "embeddings_unavailable", "No embedding provider is configured (OpenAI or Voyage).");

        var useOpenAi = !string.IsNullOrWhiteSpace(openAi.Value.ApiKey);
        var url = useOpenAi ? "https://api.openai.com/v1/embeddings" : "https://api.voyageai.com/v1/embeddings";
        object body = useOpenAi
            ? new { model = openAi.Value.EmbeddingModel, input = texts }
            : new { model = voyage.Value.Model, input = texts, input_type = isQuery ? "query" : "document" };

        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", useOpenAi ? openAi.Value.ApiKey : voyage.Value.ApiKey);
        using var response = await http.SendAsync(request, ct);
        var text = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogError("Embedding request failed: {Status} {Body}", (int)response.StatusCode, text);
            throw new AppException(502, "embeddings_failed", "The embedding service is unavailable. Please try again.");
        }
        return OpenAiParser.ParseEmbeddings(text); // Voyage uses the same response shape
    }
}

// ------------------------------------------------------------------ Tavily web research
public sealed class TavilySearch(HttpClient http, IOptions<TavilyOptions> options, ILogger<TavilySearch> logger)
{
    public bool Available => !string.IsNullOrWhiteSpace(options.Value.ApiKey);

    public async Task<IReadOnlyList<WebResult>> SearchAsync(string query, CancellationToken ct)
    {
        if (!Available) throw new AppException(501, "research_unavailable", "Web research is not available right now.");
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.tavily.com/search")
            {
                Content = JsonContent.Create(new { query = query.Length > 380 ? query[..380] : query, max_results = 4, search_depth = "basic", include_answer = false })
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.Value.ApiKey);
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Tavily search failed: {Status}", (int)response.StatusCode);
                return []; // research is a bonus: the consultant still answers without it
            }
            return ToolResponseParser.ParseTavily(await response.Content.ReadAsStringAsync(ct));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Tavily unreachable.");
            return [];
        }
    }
}

// ------------------------------------------------------------------ voice
public sealed class SpeechService(HttpClient http, IOptions<DeepgramOptions> deepgram, IOptions<ElevenLabsOptions> eleven, ILogger<SpeechService> logger)
{
    public const int MaxAudioBytes = 10 * 1024 * 1024;
    public const int MaxSpeakChars = 1500;

    public bool TranscriptionAvailable => !string.IsNullOrWhiteSpace(deepgram.Value.ApiKey);
    public bool SpeechAvailable => !string.IsNullOrWhiteSpace(eleven.Value.ApiKey);

    public async Task<string> TranscribeAsync(byte[] audio, string contentType, CancellationToken ct)
    {
        if (!TranscriptionAvailable) throw new AppException(501, "voice_unavailable", "Voice input is not available right now.");
        var o = deepgram.Value;
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"https://api.deepgram.com/v1/listen?model={Uri.EscapeDataString(o.Model)}&smart_format=true&language={Uri.EscapeDataString(o.Language)}")
        { Content = new ByteArrayContent(audio) };
        request.Content.Headers.ContentType = MediaTypeHeaderValue.TryParse(contentType, out var ct2) ? ct2 : new MediaTypeHeaderValue("audio/webm");
        request.Headers.Authorization = new AuthenticationHeaderValue("Token", o.ApiKey);

        using var response = await http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogError("Deepgram failed: {Status} {Body}", (int)response.StatusCode, body);
            throw new AppException(502, "voice_failed", "We could not understand the recording. Please try again.");
        }
        return ToolResponseParser.ParseDeepgramTranscript(body);
    }

    public async Task<byte[]> SpeakAsync(string text, CancellationToken ct)
    {
        if (!SpeechAvailable) throw new AppException(501, "voice_unavailable", "Voice replies are not available right now.");
        var o = eleven.Value;
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"https://api.elevenlabs.io/v1/text-to-speech/{Uri.EscapeDataString(o.VoiceId)}?output_format=mp3_44100_128")
        { Content = JsonContent.Create(new { text, model_id = o.Model }) };
        request.Headers.Add("xi-api-key", o.ApiKey);

        using var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogError("ElevenLabs failed: {Status} {Body}", (int)response.StatusCode, await response.Content.ReadAsStringAsync(ct));
            throw new AppException(502, "voice_failed", "We could not generate the voice reply. Please try again.");
        }
        return await response.Content.ReadAsByteArrayAsync(ct);
    }
}
