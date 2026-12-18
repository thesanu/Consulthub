using System.Text.Json;

namespace ConsultHub.Logic.Billing;

public enum UsageKind { Message, Report, Voice }

/// <summary>What a plan allows. Stored as JSON on the plan row so plans can be edited without code changes.</summary>
public sealed record PlanEntitlements(
    int DailyMessages,
    int MonthlyReports,
    IReadOnlyList<string> Consultants,
    string ChatModel,
    string ReportModel,
    int MaxReplyTokens,
    int HistoryMessages,
    bool WebResearch = false,
    bool Voice = false)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static PlanEntitlements Free { get; } = new(10, 0, ["career"], "claude-haiku-5-5", "claude-sonnet-5-5", 700, 12);

    public static PlanEntitlements Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Free;
        try { return JsonSerializer.Deserialize<PlanEntitlements>(json, JsonOptions) ?? Free; }
        catch (JsonException) { return Free; }
    }

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);
}

public sealed record EntitlementDecision(bool Allowed, string? Code, string? Message)
{
    public static EntitlementDecision Allow { get; } = new(true, null, null);
    public static EntitlementDecision Deny(string code, string message) => new(false, code, message);
}

public static class EntitlementChecker
{
    public static EntitlementDecision Check(PlanEntitlements plan, UsageKind kind, string consultantId, int messagesToday, int reportsThisMonth)
    {
        if (kind == UsageKind.Voice)
        {
            return plan.Voice
                ? EntitlementDecision.Allow
                : EntitlementDecision.Deny("voice_not_in_plan", "Voice is not included in your plan. Upgrade to talk to your consultant.");
        }

        if (!plan.Consultants.Contains(consultantId, StringComparer.OrdinalIgnoreCase))
            return EntitlementDecision.Deny("consultant_not_in_plan", "Your plan does not include this consultant. Upgrade to unlock it.");

        if (kind == UsageKind.Message)
        {
            return messagesToday >= plan.DailyMessages
                ? EntitlementDecision.Deny("daily_limit_reached", $"You have used all {plan.DailyMessages} messages for today. Your limit resets at midnight UTC, or you can upgrade.")
                : EntitlementDecision.Allow;
        }

        if (plan.MonthlyReports <= 0)
            return EntitlementDecision.Deny("reports_not_in_plan", "Reports are not included in your plan. Upgrade to generate roadmaps.");
        return reportsThisMonth >= plan.MonthlyReports
            ? EntitlementDecision.Deny("monthly_report_limit_reached", $"You have used all {plan.MonthlyReports} reports for this month.")
            : EntitlementDecision.Allow;
    }
}
