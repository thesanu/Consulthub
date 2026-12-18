using System.Text;
using System.Text.Json;
using ConsultHub.Ai.Data;
using ConsultHub.Ai.Domain;
using ConsultHub.Logic.Ai;
using ConsultHub.Logic.Chat;
using ConsultHub.Shared.Errors;
using Microsoft.EntityFrameworkCore;

namespace ConsultHub.Ai.Services;

public sealed record CreateConversationRequest(string? ConsultantId, Dictionary<string, string>? Intake);
public sealed record SendMessageRequest(string? Content, bool Research = false);
public sealed record BookmarkRequest(bool Value);
public sealed record FeedbackRequest(int Value);
public sealed record ConversationDto(Guid Id, string ConsultantId, string Title, bool IsBookmarked, DateTime CreatedAt, DateTime UpdatedAt);
public sealed record MessageDto(Guid Id, string Role, string Content, DateTime CreatedAt, int Feedback, IReadOnlyList<WebResult>? Sources = null);
public sealed record ConversationDetailDto(ConversationDto Conversation, IReadOnlyList<MessageDto> Messages, IReadOnlyDictionary<string, string> Intake);
public sealed record ReportDto(Guid Id, Guid ConversationId, string ConsultantId, string Title, string Markdown, DateTime CreatedAt);
public sealed record UsageInfo(int InputTokens, int OutputTokens);
public sealed record StreamEvent(string Type, string? Text = null, Guid? MessageId = null, string? Code = null, string? Message = null, UsageInfo? Usage = null, IReadOnlyList<WebResult>? Sources = null);

public sealed record PreparedMessage(
    Conversation Conversation, bool Crisis, string System, IReadOnlyList<ChatTurn> Turns, string Model, int MaxTokens,
    IReadOnlyList<WebResult>? Sources = null);

public sealed class ChatService(
    AiDbContext db,
    IChatModel model,
    BillingClient billing,
    CoreClient core,
    KnowledgeService knowledge,
    TavilySearch tavily,
    TimeProvider clock,
    ILogger<ChatService> logger)
{
    private const int MaxMessageChars = 4000;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    // ------------------------------------------------------------ conversations
    public async Task<ConversationDto> CreateConversationAsync(Guid userId, CreateConversationRequest request, CancellationToken ct)
    {
        var consultant = ConsultantCatalog.Find(request.ConsultantId)
                         ?? throw AppException.NotFound("consultant_not_found", "That consultant does not exist.");
        var error = ConsultantCatalog.ValidateIntake(consultant, request.Intake);
        if (error is not null) throw AppException.BadRequest("validation_failed", error);

        var check = await billing.CheckAsync(userId, "message", consultant.Id, ct);
        if (!check.Allowed && check.Code == "consultant_not_in_plan")
            throw new AppException(402, check.Code, check.Message ?? "Your plan does not include this consultant.");

        // Keep only answers to the known questions.
        var intake = consultant.Intake
            .Where(q => request.Intake is not null && request.Intake.TryGetValue(q.Id, out var v) && !string.IsNullOrWhiteSpace(v))
            .ToDictionary(q => q.Id, q => request.Intake![q.Id].Trim());

        var now = Now;
        var conversation = new Conversation
        {
            UserId = userId, ConsultantId = consultant.Id, Title = consultant.Name,
            IntakeJson = JsonSerializer.Serialize(intake, Json), CreatedAt = now, UpdatedAt = now
        };
        db.Conversations.Add(conversation);
        await db.SaveChangesAsync(ct);
        return ToDto(conversation);
    }

    public async Task<IReadOnlyList<ConversationDto>> ListConversationsAsync(Guid userId, string? q, bool bookmarkedOnly, CancellationToken ct)
    {
        var query = db.Conversations.AsNoTracking().Where(c => c.UserId == userId);
        if (bookmarkedOnly) query = query.Where(c => c.IsBookmarked);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLowerInvariant();
            query = query.Where(c => c.Title.ToLower().Contains(term)
                                     || db.Messages.Any(m => m.ConversationId == c.Id && m.Content.ToLower().Contains(term)));
        }
        return (await query.OrderByDescending(c => c.UpdatedAt).Take(100).ToListAsync(ct)).Select(ToDto).ToList();
    }

    public async Task<ConversationDetailDto> GetConversationAsync(Guid userId, Guid id, CancellationToken ct)
    {
        var conversation = await FindOwnedAsync(userId, id, track: false, ct);
        var rows = await db.Messages.AsNoTracking().Where(m => m.ConversationId == id).OrderBy(m => m.CreatedAt).ToListAsync(ct);
        var messages = rows.Select(m => new MessageDto(m.Id, m.Role, m.Content, m.CreatedAt, m.Feedback, ReadSources(m.SourcesJson))).ToList();
        return new ConversationDetailDto(ToDto(conversation), messages, ReadIntake(conversation));
    }

    public async Task DeleteConversationAsync(Guid userId, Guid id, CancellationToken ct)
    {
        var conversation = await FindOwnedAsync(userId, id, track: true, ct);
        db.Conversations.Remove(conversation); // messages and reports are removed with it
        await db.SaveChangesAsync(ct);
    }

    public async Task SetBookmarkAsync(Guid userId, Guid id, bool value, CancellationToken ct)
    {
        var conversation = await FindOwnedAsync(userId, id, track: true, ct);
        conversation.IsBookmarked = value;
        await db.SaveChangesAsync(ct);
    }

    public async Task SetFeedbackAsync(Guid userId, Guid messageId, int value, CancellationToken ct)
    {
        if (value is < -1 or > 1) throw AppException.BadRequest("validation_failed", "Feedback must be -1, 0 or 1.");
        var message = await (from m in db.Messages
                             join c in db.Conversations on m.ConversationId equals c.Id
                             where m.Id == messageId && c.UserId == userId && m.Role == "assistant"
                             select m).SingleOrDefaultAsync(ct)
                      ?? throw AppException.NotFound("message_not_found", "Message not found.");
        message.Feedback = value;
        await db.SaveChangesAsync(ct);
    }

    // ------------------------------------------------------------ messages
    /// <summary>
    /// Everything that can fail with a normal HTTP error (validation, consent, plan limits) happens here,
    /// before the response switches to streaming.
    /// </summary>
    public async Task<PreparedMessage> PrepareMessageAsync(Guid userId, Guid conversationId, string? rawContent, bool research, CancellationToken ct)
    {
        var content = rawContent?.Trim() ?? "";
        if (content.Length == 0) throw AppException.BadRequest("validation_failed", "Write a message first.");
        if (content.Length > MaxMessageChars) throw AppException.BadRequest("validation_failed", $"Messages can be up to {MaxMessageChars} characters.");

        var conversation = await FindOwnedAsync(userId, conversationId, track: true, ct);
        var consultant = ConsultantCatalog.Find(conversation.ConsultantId)
                         ?? throw AppException.NotFound("consultant_not_found", "That consultant is no longer available.");

        // A message that looks like a personal crisis is never sent to the model and does not use up quota.
        if (SafetyFilter.IsCrisis(content))
        {
            await AddUserMessageAsync(conversation, content, ct);
            return new PreparedMessage(conversation, true, "", [], "safety-filter", 0);
        }

        var context = await core.GetAiContextAsync(userId, ct);
        if (!context.AiProcessingConsent)
            throw AppException.Forbidden("consent_required", "Please accept the AI processing consent in Settings to use the AI consultants.");

        var check = await billing.CheckAsync(userId, "message", conversation.ConsultantId, ct);
        if (!check.Allowed) throw new AppException(402, check.Code ?? "limit_reached", check.Message ?? "Your plan limit has been reached.");

        IReadOnlyList<WebResult>? web = null;
        if (research)
        {
            if (!check.WebResearch) throw new AppException(402, "research_not_in_plan", "Web research is not included in your plan. Upgrade to use it.");
            web = await tavily.SearchAsync(content, ct);
        }
        var reference = await knowledge.SearchAsync(conversation.ConsultantId, content, ct);

        await AddUserMessageAsync(conversation, content, ct);

        var recent = await db.Messages.AsNoTracking().Where(m => m.ConversationId == conversationId)
            .OrderByDescending(m => m.CreatedAt).Take(60).ToListAsync(ct);
        recent.Reverse();
        var turns = HistoryTrimmer.Prepare(recent.Select(m => new ChatTurn(m.Role, m.Content)), check.HistoryMessages);
        var system = ConsultantCatalog.BuildSystemPrompt(consultant, ReadIntake(conversation), context.AgeGroup, reference, web);

        return new PreparedMessage(conversation, false, system, turns, check.ChatModel, check.MaxReplyTokens, web);
    }

    private async Task AddUserMessageAsync(Conversation conversation, string content, CancellationToken ct)
    {
        var now = Now;
        var isFirst = !await db.Messages.AnyAsync(m => m.ConversationId == conversation.Id, ct);
        db.Messages.Add(new ChatMessage { ConversationId = conversation.Id, Role = "user", Content = content, CreatedAt = now });
        if (isFirst) conversation.Title = content.Length > 60 ? content[..60].TrimEnd() + "..." : content;
        conversation.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Streams the reply through <paramref name="emit"/>, then saves it and records usage even if the browser disconnected.</summary>
    public async Task RunAsync(PreparedMessage prepared, Func<StreamEvent, Task> emit, CancellationToken ct)
    {
        var conversation = prepared.Conversation;

        if (prepared.Crisis)
        {
            var saved = await SaveAssistantAsync(conversation, SafetyFilter.CrisisReply, "safety-filter", 0, 0);
            await TryEmitAsync(emit, new StreamEvent("delta", Text: SafetyFilter.CrisisReply));
            await TryEmitAsync(emit, new StreamEvent("done", MessageId: saved.Id, Usage: new UsageInfo(0, 0)));
            return;
        }

        var text = new StringBuilder();
        int inputTokens = 0, outputTokens = 0;
        string? failure = null;
        var actualModel = prepared.Model;

        try
        {
            await foreach (var chunk in model.StreamAsync(new ModelRequest(prepared.Model, prepared.System, prepared.Turns, prepared.MaxTokens), ct))
            {
                switch (chunk)
                {
                    case TextChunk t:
                        text.Append(t.Text);
                        await emit(new StreamEvent("delta", Text: t.Text));
                        break;
                    case ModelInfoChunk info:
                        actualModel = info.Model;
                        break;
                    case UsageChunk u:
                        if (u.InputTokens is { } i) inputTokens = i;
                        if (u.OutputTokens is { } o) outputTokens = o;
                        break;
                    case ErrorChunk e:
                        logger.LogError("Model error for conversation {ConversationId}: {Message}", conversation.Id, e.Message);
                        failure = "ai_unavailable";
                        break;
                }
                if (failure is not null) break;
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException)
        {
            // The browser went away mid-reply; keep what was generated.
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Model request failed for conversation {ConversationId}.", conversation.Id);
            failure = "ai_unavailable";
        }

        Guid? messageId = null;
        if (text.Length > 0)
        {
            if (outputTokens == 0) outputTokens = Math.Max(1, text.Length / 4);
            if (inputTokens == 0) inputTokens = Math.Max(1, (prepared.System.Length + prepared.Turns.Sum(t => t.Content.Length)) / 4);
            messageId = (await SaveAssistantAsync(conversation, text.ToString(), actualModel, inputTokens, outputTokens, prepared.Sources)).Id;
        }
        if (inputTokens + outputTokens > 0)
            await billing.RecordUsageAsync(conversation.UserId, "message", conversation.ConsultantId, actualModel, inputTokens, outputTokens);

        if (ct.IsCancellationRequested) return;
        if (failure is not null)
            await TryEmitAsync(emit, new StreamEvent("error", Code: failure, Message: "The AI service is temporarily unavailable. Please try again in a moment."));
        else
            await TryEmitAsync(emit, new StreamEvent("done", MessageId: messageId, Usage: new UsageInfo(inputTokens, outputTokens), Sources: prepared.Sources));
    }

    private static async Task TryEmitAsync(Func<StreamEvent, Task> emit, StreamEvent evt)
    {
        try { await emit(evt); }
        catch (Exception ex) when (ex is OperationCanceledException or IOException) { }
    }

    private async Task<ChatMessage> SaveAssistantAsync(Conversation conversation, string content, string modelName, int inputTokens, int outputTokens, IReadOnlyList<WebResult>? sources = null)
    {
        var message = new ChatMessage
        {
            ConversationId = conversation.Id, Role = "assistant", Content = content, Model = modelName,
            InputTokens = inputTokens, OutputTokens = outputTokens, CreatedAt = Now,
            SourcesJson = sources is { Count: > 0 } ? JsonSerializer.Serialize(sources, Json) : null
        };
        db.Messages.Add(message);
        conversation.UpdatedAt = message.CreatedAt;
        await db.SaveChangesAsync(CancellationToken.None); // must succeed even when the request was cancelled
        return message;
    }

    // ------------------------------------------------------------ reports
    public async Task<ReportDto> GenerateReportAsync(Guid userId, Guid conversationId, CancellationToken ct)
    {
        var conversation = await FindOwnedAsync(userId, conversationId, track: false, ct);
        var consultant = ConsultantCatalog.Find(conversation.ConsultantId)
                         ?? throw AppException.NotFound("consultant_not_found", "That consultant is no longer available.");

        var messages = await db.Messages.AsNoTracking().Where(m => m.ConversationId == conversationId)
            .OrderBy(m => m.CreatedAt).ToListAsync(ct);
        if (messages.Count(m => m.Role == "assistant") < 1 || messages.Count(m => m.Role == "user") < 1)
            throw AppException.BadRequest("not_enough_conversation", "Chat with the consultant a little first, then generate your report.");

        var context = await core.GetAiContextAsync(userId, ct);
        if (!context.AiProcessingConsent)
            throw AppException.Forbidden("consent_required", "Please accept the AI processing consent in Settings to use the AI consultants.");

        var check = await billing.CheckAsync(userId, "report", conversation.ConsultantId, ct);
        if (!check.Allowed) throw new AppException(402, check.Code ?? "limit_reached", check.Message ?? "Your plan limit has been reached.");

        var turns = messages.Select(m => new ChatTurn(m.Role, m.Content)).ToList();
        turns.Add(new ChatTurn("user", ConsultantCatalog.ReportInstruction));
        var prepared = HistoryTrimmer.Prepare(turns, 40);
        var system = ConsultantCatalog.BuildSystemPrompt(consultant, ReadIntake(conversation), context.AgeGroup);

        var completion = await model.CompleteAsync(new ModelRequest(check.ReportModel, system, prepared, 3000, IsReport: true), ct);
        var usedModel = completion.Model ?? check.ReportModel;
        if (string.IsNullOrWhiteSpace(completion.Text))
            throw new AppException(502, "ai_unavailable", "The AI service returned an empty report. Please try again.");

        await billing.RecordUsageAsync(userId, "report", conversation.ConsultantId, usedModel, completion.InputTokens, completion.OutputTokens);

        var report = new Report
        {
            ConversationId = conversationId, UserId = userId, ConsultantId = conversation.ConsultantId,
            Title = ExtractTitle(completion.Text), Markdown = completion.Text, Model = usedModel, CreatedAt = Now
        };
        db.Reports.Add(report);
        await db.SaveChangesAsync(ct);
        return ToDto(report);
    }

    public async Task<IReadOnlyList<ReportDto>> ListReportsAsync(Guid userId, CancellationToken ct) =>
        (await db.Reports.AsNoTracking().Where(r => r.UserId == userId).OrderByDescending(r => r.CreatedAt).Take(100).ToListAsync(ct))
        .Select(ToDto).ToList();

    public async Task<ReportDto> GetReportAsync(Guid userId, Guid id, CancellationToken ct) =>
        ToDto(await db.Reports.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id && r.UserId == userId, ct)
              ?? throw AppException.NotFound("report_not_found", "Report not found."));

    public async Task DeleteReportAsync(Guid userId, Guid id, CancellationToken ct)
    {
        var report = await db.Reports.SingleOrDefaultAsync(r => r.Id == id && r.UserId == userId, ct)
                     ?? throw AppException.NotFound("report_not_found", "Report not found.");
        db.Reports.Remove(report);
        await db.SaveChangesAsync(ct);
    }

    // ------------------------------------------------------------ helpers
    private async Task<Conversation> FindOwnedAsync(Guid userId, Guid id, bool track, CancellationToken ct)
    {
        var query = track ? db.Conversations : db.Conversations.AsNoTracking();
        return await query.SingleOrDefaultAsync(c => c.Id == id && c.UserId == userId, ct)
               ?? throw AppException.NotFound("conversation_not_found", "Conversation not found.");
    }

    private static IReadOnlyDictionary<string, string> ReadIntake(Conversation c)
    {
        try { return JsonSerializer.Deserialize<Dictionary<string, string>>(c.IntakeJson, Json) ?? new(); }
        catch (JsonException) { return new Dictionary<string, string>(); }
    }

    private static IReadOnlyList<WebResult>? ReadSources(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<List<WebResult>>(json, Json); }
        catch (JsonException) { return null; }
    }

    private static string ExtractTitle(string markdown)
    {
        var line = markdown.Split('\n').FirstOrDefault(l => l.StartsWith("# ", StringComparison.Ordinal));
        var title = line?[2..].Trim();
        return string.IsNullOrWhiteSpace(title) ? "Guidance report" : (title.Length > 160 ? title[..160] : title);
    }

    private static ConversationDto ToDto(Conversation c) => new(c.Id, c.ConsultantId, c.Title, c.IsBookmarked, c.CreatedAt, c.UpdatedAt);
    private static ReportDto ToDto(Report r) => new(r.Id, r.ConversationId, r.ConsultantId, r.Title, r.Markdown, r.CreatedAt);
}
