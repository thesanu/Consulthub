using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using ConsultHub.Ai.Services;
using ConsultHub.Logic.Ai;
using ConsultHub.Shared.Errors;
using ConsultHub.Shared.Security;

namespace ConsultHub.Ai.Endpoints;

public static class AiEndpoints
{
    private static readonly JsonSerializerOptions SseJson = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    private static Guid Id(ClaimsPrincipal u) => u.GetUserId() ?? throw AppException.Unauthorized("invalid_token", "Invalid access token.");

    public static IEndpointRouteBuilder MapAiEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("").RequireAuthorization(JwtAuthExtensions.AuthenticatedPolicy);

        api.MapGet("/consultants", () => Results.Ok(ConsultantCatalog.All.Select(c => new { c.Id, c.Name, c.Tagline, c.Description, c.Intake })));

        api.MapPost("/conversations", async (CreateConversationRequest body, ClaimsPrincipal u, ChatService s, CancellationToken ct) =>
            Results.Ok(await s.CreateConversationAsync(Id(u), body, ct)));
        api.MapGet("/conversations", async (string? q, bool? bookmarked, ClaimsPrincipal u, ChatService s, CancellationToken ct) =>
            Results.Ok(await s.ListConversationsAsync(Id(u), q, bookmarked ?? false, ct)));
        api.MapGet("/conversations/{id:guid}", async (Guid id, ClaimsPrincipal u, ChatService s, CancellationToken ct) =>
            Results.Ok(await s.GetConversationAsync(Id(u), id, ct)));
        api.MapDelete("/conversations/{id:guid}", async (Guid id, ClaimsPrincipal u, ChatService s, CancellationToken ct) =>
        {
            await s.DeleteConversationAsync(Id(u), id, ct);
            return Results.NoContent();
        });
        api.MapPost("/conversations/{id:guid}/bookmark", async (Guid id, BookmarkRequest body, ClaimsPrincipal u, ChatService s, CancellationToken ct) =>
        {
            await s.SetBookmarkAsync(Id(u), id, body.Value, ct);
            return Results.NoContent();
        });

        // Server-sent events: data: {"type":"delta","text":"..."} ... data: {"type":"done",...}
        api.MapPost("/conversations/{id:guid}/messages", async (Guid id, SendMessageRequest body, ClaimsPrincipal u, ChatService s, HttpContext http, CancellationToken ct) =>
        {
            var prepared = await s.PrepareMessageAsync(Id(u), id, body.Content, body.Research, ct); // normal HTTP errors happen before streaming starts

            http.Response.ContentType = "text/event-stream";
            http.Response.Headers.CacheControl = "no-cache";
            http.Response.Headers["X-Accel-Buffering"] = "no";

            await s.RunAsync(prepared, async evt =>
            {
                await http.Response.WriteAsync($"data: {JsonSerializer.Serialize(evt, SseJson)}\n\n", ct);
                await http.Response.Body.FlushAsync(ct);
            }, ct);
        });

        api.MapPost("/messages/{id:guid}/feedback", async (Guid id, FeedbackRequest body, ClaimsPrincipal u, ChatService s, CancellationToken ct) =>
        {
            await s.SetFeedbackAsync(Id(u), id, body.Value, ct);
            return Results.NoContent();
        });

        api.MapPost("/conversations/{id:guid}/report", async (Guid id, ClaimsPrincipal u, ChatService s, CancellationToken ct) =>
            Results.Ok(await s.GenerateReportAsync(Id(u), id, ct)));
        api.MapGet("/reports", async (ClaimsPrincipal u, ChatService s, CancellationToken ct) => Results.Ok(await s.ListReportsAsync(Id(u), ct)));
        api.MapGet("/reports/{id:guid}", async (Guid id, ClaimsPrincipal u, ChatService s, CancellationToken ct) => Results.Ok(await s.GetReportAsync(Id(u), id, ct)));
        api.MapDelete("/reports/{id:guid}", async (Guid id, ClaimsPrincipal u, ChatService s, CancellationToken ct) =>
        {
            await s.DeleteReportAsync(Id(u), id, ct);
            return Results.NoContent();
        });

        // ---- voice (plan feature): speech to text and text to speech
        api.MapGet("/voice/status", (SpeechService speech) => Results.Ok(new { transcription = speech.TranscriptionAvailable, speech = speech.SpeechAvailable }));
        api.MapPost("/voice/transcribe", async (HttpRequest request, ClaimsPrincipal u, SpeechService speech, BillingClient billing, CancellationToken ct) =>
        {
            var userId = Id(u);
            var check = await billing.CheckAsync(userId, "voice", "", ct);
            if (!check.Allowed) throw new AppException(402, check.Code ?? "voice_not_in_plan", check.Message ?? "Voice is not included in your plan.");
            if (request.ContentLength is > SpeechService.MaxAudioBytes) throw AppException.BadRequest("validation_failed", "The recording is too long (10 MB max).");

            using var buffer = new MemoryStream();
            await request.Body.CopyToAsync(buffer, ct);
            if (buffer.Length == 0) throw AppException.BadRequest("validation_failed", "No audio was received.");
            if (buffer.Length > SpeechService.MaxAudioBytes) throw AppException.BadRequest("validation_failed", "The recording is too long (10 MB max).");

            var text = await speech.TranscribeAsync(buffer.ToArray(), request.ContentType ?? "audio/webm", ct);
            return Results.Ok(new { text });
        });
        api.MapPost("/voice/speak", async (SpeakRequest body, ClaimsPrincipal u, SpeechService speech, BillingClient billing, CancellationToken ct) =>
        {
            var check = await billing.CheckAsync(Id(u), "voice", "", ct);
            if (!check.Allowed) throw new AppException(402, check.Code ?? "voice_not_in_plan", check.Message ?? "Voice is not included in your plan.");
            var text = body.Text?.Trim() ?? "";
            if (text.Length == 0 || text.Length > SpeechService.MaxSpeakChars) throw AppException.BadRequest("validation_failed", $"Text must be 1-{SpeechService.MaxSpeakChars} characters.");
            return Results.File(await speech.SpeakAsync(text, ct), "audio/mpeg");
        });

        // ---- knowledge base (super admin)
        var admin = app.MapGroup("/admin").RequireAuthorization(JwtAuthExtensions.SuperAdminPolicy);
        admin.MapGet("/knowledge", async (KnowledgeService k, EmbeddingService e, CancellationToken ct) =>
            Results.Ok(new { embeddingsAvailable = e.Available, items = await k.ListAsync(ct) }));
        admin.MapPost("/knowledge", async (AddKnowledgeRequest body, KnowledgeService k, CancellationToken ct) => Results.Ok(await k.AddAsync(body, ct)));
        admin.MapDelete("/knowledge/{id:guid}", async (Guid id, KnowledgeService k, CancellationToken ct) =>
        {
            await k.DeleteAsync(id, ct);
            return Results.NoContent();
        });

        return app;
    }
}

public sealed record SpeakRequest(string? Text);
