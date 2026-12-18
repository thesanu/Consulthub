using System.Net.Http.Json;
using ConsultHub.Shared.Errors;

namespace ConsultHub.Ai.Services;

public sealed record BillingCheck(bool Allowed, string? Code, string? Message, string PlanId, string ChatModel, string ReportModel, int MaxReplyTokens, int HistoryMessages, bool WebResearch = false, bool Voice = false);
public sealed record AiContext(string? AgeGroup, bool AiProcessingConsent);

/// <summary>Calls the billing service's internal API (plan limits, usage recording).</summary>
public sealed class BillingClient(HttpClient http, ILogger<BillingClient> logger)
{
    public async Task<BillingCheck> CheckAsync(Guid userId, string kind, string consultantId, CancellationToken ct)
    {
        try
        {
            using var response = await http.PostAsJsonAsync("internal/entitlements/check", new { userId, kind, consultantId }, ct);
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<BillingCheck>(ct))!;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            logger.LogError(ex, "Billing check failed.");
            throw new AppException(503, "billing_unavailable", "We could not check your plan right now. Please try again shortly.");
        }
    }

    /// <summary>Usage recording must never break the user's reply, so failures are logged, not thrown.</summary>
    public async Task RecordUsageAsync(Guid userId, string kind, string consultantId, string model, int inputTokens, int outputTokens)
    {
        try
        {
            using var response = await http.PostAsJsonAsync("internal/usage", new { userId, kind, consultantId, model, inputTokens, outputTokens });
            response.EnsureSuccessStatusCode();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to record usage for user {UserId} ({Kind}, {Model}, {In}/{Out} tokens).", userId, kind, model, inputTokens, outputTokens);
        }
    }
}

/// <summary>Calls the core service for the user's age group and AI-processing consent.</summary>
public sealed class CoreClient(HttpClient http, ILogger<CoreClient> logger)
{
    public async Task<AiContext> GetAiContextAsync(Guid userId, CancellationToken ct)
    {
        try
        {
            return (await http.GetFromJsonAsync<AiContext>($"internal/users/{userId}/ai-context", ct))!;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            logger.LogError(ex, "Core lookup failed.");
            throw new AppException(503, "core_unavailable", "We could not load your profile right now. Please try again shortly.");
        }
    }
}
