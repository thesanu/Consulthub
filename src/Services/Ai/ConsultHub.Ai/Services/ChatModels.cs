using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using ConsultHub.Logic.Ai;
using ConsultHub.Logic.Chat;
using ConsultHub.Shared.Errors;
using Microsoft.Extensions.Options;

namespace ConsultHub.Ai.Services;

public sealed class AnthropicOptions
{
    public string ApiKey { get; set; } = string.Empty;
}

public sealed record ModelRequest(string Model, string System, IReadOnlyList<ChatTurn> Turns, int MaxTokens, bool IsReport = false);

public interface IChatModel
{
    IAsyncEnumerable<ModelChunk> StreamAsync(ModelRequest request, CancellationToken ct);
    Task<Completion> CompleteAsync(ModelRequest request, CancellationToken ct);
}

/// <summary>Anthropic Messages API over plain HTTP (streaming via server-sent events).</summary>
public sealed class AnthropicChatModel(HttpClient http, IOptions<AnthropicOptions> options, ILogger<AnthropicChatModel> logger) : IChatModel
{
    private HttpRequestMessage Build(ModelRequest r, bool stream)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "https://api.anthropic.com/v1/messages")
        {
            Content = JsonContent.Create(new
            {
                model = r.Model,
                max_tokens = r.MaxTokens,
                system = r.System,
                stream,
                messages = r.Turns.Select(t => new { role = t.Role, content = t.Content })
            })
        };
        request.Headers.Add("x-api-key", options.Value.ApiKey);
        request.Headers.Add("anthropic-version", "2023-06-01");
        return request;
    }

    public async IAsyncEnumerable<ModelChunk> StreamAsync(ModelRequest request, [EnumeratorCancellation] CancellationToken ct)
    {
        using var message = Build(request, stream: true);
        using var response = await http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, ct);
        yield return new ModelInfoChunk("anthropic", request.Model);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogError("Anthropic request failed: {Status} {Body}", (int)response.StatusCode, await response.Content.ReadAsStringAsync(ct));
            yield return new ErrorChunk($"provider_status_{(int)response.StatusCode}");
            yield break;
        }

        using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            var payload = AnthropicParser.DataPayload(line);
            if (payload is null) continue;
            var chunk = AnthropicParser.ParseEvent(payload);
            if (chunk is not null) yield return chunk;
        }
    }

    public async Task<Completion> CompleteAsync(ModelRequest request, CancellationToken ct)
    {
        using var message = Build(request, stream: false);
        using var response = await http.SendAsync(message, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogError("Anthropic request failed: {Status} {Body}", (int)response.StatusCode, body);
            throw new AppException(502, "ai_unavailable", "The AI service is temporarily unavailable. Please try again in a moment.");
        }
        return AnthropicParser.ParseCompletion(body) with { Model = request.Model };
    }
}

/// <summary>Used when no Anthropic key is configured, so the whole product can be tried end to end.</summary>
public sealed class MockChatModel : IChatModel
{
    public async IAsyncEnumerable<ModelChunk> StreamAsync(ModelRequest request, [EnumeratorCancellation] CancellationToken ct)
    {
        var lastUser = request.Turns.LastOrDefault(t => t.Role == "user")?.Content ?? "";
        var snippet = lastUser.Length > 80 ? lastUser[..80] + "..." : lastUser;
        var reply =
            "*Demo mode: no AI key is configured on the server, so this is a sample reply.*\n\n" +
            $"Thanks for sharing. Here is how I would approach \"{snippet}\":\n\n" +
            "1. Be clear about what matters most to you (interest, income, stability, location).\n" +
            "2. Shortlist two or three realistic options and compare their trade-offs.\n" +
            "3. Pick one small step you can take this week to test your choice.\n\n" +
            "Tell me more about your situation and I will make this specific.";

        yield return new ModelInfoChunk("mock", "demo");
        yield return new UsageChunk(Estimate(request.System) + request.Turns.Sum(t => Estimate(t.Content)), null);
        foreach (var word in reply.Split(' '))
        {
            ct.ThrowIfCancellationRequested();
            await Task.Delay(15, ct);
            yield return new TextChunk(word + " ");
        }
        yield return new UsageChunk(null, Estimate(reply));
        yield return new StopChunk();
    }

    public Task<Completion> CompleteAsync(ModelRequest request, CancellationToken ct)
    {
        const string text =
            "# Your guidance report (demo)\n\n" +
            "*Demo mode: no AI key is configured, so this is a sample report.*\n\n" +
            "## Summary\nA short summary of your situation and goals appears here.\n\n" +
            "## Strengths and interests noticed\n- Strength one\n- Strength two\n\n" +
            "## Recommended paths\n1. **Path A** - why it fits, main trade-off.\n2. **Path B** - why it fits, main trade-off.\n\n" +
            "## 30-60-90 day action plan\n- [ ] Days 1-30: explore and shortlist\n- [ ] Days 31-60: build one skill or project\n- [ ] Days 61-90: apply and review\n\n" +
            "## Skills and learning to prioritise\n- Skill one\n- Skill two\n\n" +
            "## Risks, unknowns and things to verify\n- Verify details with official sources.\n\n" +
            "## Next step this week\nChoose one action from the plan and schedule it.\n";
        return Task.FromResult(new Completion(text, Estimate(request.System) + request.Turns.Sum(t => Estimate(t.Content)), Estimate(text), "demo"));
    }

    private static int Estimate(string text) => Math.Max(1, text.Length / 4);
}

public sealed class OpenAiOptions
{
    public string ApiKey { get; set; } = string.Empty;
    public string ChatModel { get; set; } = "gpt-4o-mini";
    public string ReportModel { get; set; } = "gpt-4o";
    public string EmbeddingModel { get; set; } = "text-embedding-3-small";
}

/// <summary>OpenAI Chat Completions over plain HTTP. Uses its own model names (from config), not the plan's Claude model names.</summary>
public sealed class OpenAiChatModel(HttpClient http, IOptions<OpenAiOptions> options, ILogger<OpenAiChatModel> logger) : IChatModel
{
    private HttpRequestMessage Build(ModelRequest r, string model, bool stream)
    {
        var messages = new List<object> { new { role = "system", content = r.System } };
        messages.AddRange(r.Turns.Select(t => (object)new { role = t.Role, content = t.Content }));

        object body = stream
            ? new { model, messages, max_completion_tokens = r.MaxTokens, stream = true, stream_options = new { include_usage = true } }
            : new { model, messages, max_completion_tokens = r.MaxTokens };

        var request = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/chat/completions") { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", options.Value.ApiKey);
        return request;
    }

    private string ModelFor(ModelRequest r) => r.IsReport ? options.Value.ReportModel : options.Value.ChatModel;

    public async IAsyncEnumerable<ModelChunk> StreamAsync(ModelRequest request, [EnumeratorCancellation] CancellationToken ct)
    {
        var model = ModelFor(request);
        using var message = Build(request, model, stream: true);
        using var response = await http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogError("OpenAI request failed: {Status} {Body}", (int)response.StatusCode, await response.Content.ReadAsStringAsync(ct));
            yield return new ErrorChunk($"provider_status_{(int)response.StatusCode}");
            yield break;
        }

        yield return new ModelInfoChunk("openai", model);
        using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            var payload = AnthropicParser.DataPayload(line); // same "data:" framing
            if (payload is null) continue;
            var chunk = OpenAiParser.ParseEvent(payload);
            if (chunk is not null) yield return chunk;
        }
    }

    public async Task<Completion> CompleteAsync(ModelRequest request, CancellationToken ct)
    {
        var model = ModelFor(request);
        using var message = Build(request, model, stream: false);
        using var response = await http.SendAsync(message, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogError("OpenAI request failed: {Status} {Body}", (int)response.StatusCode, body);
            throw new AppException(502, "ai_unavailable", "The AI service is temporarily unavailable. Please try again in a moment.");
        }
        return OpenAiParser.ParseCompletion(body) with { Model = model };
    }
}

/// <summary>
/// Tries providers in order. If one fails before producing any text (error, outage, rate limit), the next one answers.
/// Once text has started streaming the answer stays with that provider.
/// </summary>
public sealed class FallbackChatModel(IReadOnlyList<(string Name, IChatModel Model)> providers, ILogger<FallbackChatModel> logger) : IChatModel
{
    public async IAsyncEnumerable<ModelChunk> StreamAsync(ModelRequest request, [EnumeratorCancellation] CancellationToken ct)
    {
        for (var i = 0; i < providers.Count; i++)
        {
            var (name, model) = providers[i];
            var isLast = i == providers.Count - 1;
            var started = false;
            var pending = new List<ModelChunk>();      // chunks seen before the first text (model info, usage)
            var failed = false;

            IAsyncEnumerator<ModelChunk>? enumerator = null;
            try
            {
                enumerator = model.StreamAsync(request, ct).GetAsyncEnumerator(ct);
                while (true)
                {
                    bool has;
                    try { has = await enumerator.MoveNextAsync(); }
                    catch (Exception ex) when (!started && !isLast && ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
                    {
                        logger.LogWarning(ex, "AI provider {Provider} failed before answering; trying the next one.", name);
                        failed = true;
                        break;
                    }
                    if (!has) break;

                    var chunk = enumerator.Current;
                    if (chunk is ErrorChunk error && !started && !isLast)
                    {
                        logger.LogWarning("AI provider {Provider} returned an error ({Message}); trying the next one.", name, error.Message);
                        failed = true;
                        break;
                    }
                    if (!started && chunk is TextChunk)
                    {
                        started = true;
                        foreach (var earlier in pending) yield return earlier;
                        pending.Clear();
                    }
                    if (started || chunk is ErrorChunk) yield return chunk;
                    else pending.Add(chunk);
                }
            }
            finally
            {
                if (enumerator is not null) await enumerator.DisposeAsync();
            }

            if (!failed)
            {
                foreach (var leftover in pending) yield return leftover; // e.g. an empty answer: still pass usage along
                yield break;
            }
        }
    }

    public async Task<Completion> CompleteAsync(ModelRequest request, CancellationToken ct)
    {
        for (var i = 0; i < providers.Count; i++)
        {
            try { return await providers[i].Model.CompleteAsync(request, ct); }
            catch (Exception ex) when (i < providers.Count - 1 && ex is AppException or HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "AI provider {Provider} failed; trying the next one.", providers[i].Name);
            }
        }
        throw new AppException(502, "ai_unavailable", "The AI service is temporarily unavailable. Please try again in a moment.");
    }
}
