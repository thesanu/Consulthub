namespace ConsultHub.Logic.Notifications;

/// <param name="Transactional">Sent by email even if the user switched marketing-style email off (receipts, security).</param>
/// <param name="SmsBody">Short text for SMS and WhatsApp (two template variables on DLT/Meta templates); null = not sent by SMS.</param>
public sealed record NotificationTemplate(string Title, string Body, string? SmsBody, bool Transactional);

public static class NotificationTemplates
{
    private static readonly Dictionary<string, NotificationTemplate> Templates = new(StringComparer.OrdinalIgnoreCase)
    {
        ["welcome"] = new("Welcome to ConsultHub, {name}",
            "Your email is verified. Complete your profile and start your first conversation with an AI consultant.", null, false),
        ["payment_receipt"] = new("Payment received: {plan} plan",
            "Thank you, {name}. We received {amount} for the {plan} plan, active until {until}. Invoice {invoice}.",
            "{plan} plan active until {until}", true),
        ["plan_activated"] = new("Your {plan} plan is active",
            "Your {plan} plan is active until {until}. Enjoy your consultants and reports.", "{plan} plan active until {until}", true),
        ["refund_processed"] = new("Refund processed",
            "We refunded {amount} for invoice {invoice}. It can take 5-7 working days to appear in your account.",
            "Refund of {amount} processed", true),
        ["security_alert"] = new("Security alert",
            "{message}", "Security alert on your account", true),
        ["test"] = new("Test notification",
            "This is a test message from ConsultHub. If you can read this, the channel works.", "ConsultHub test message", true),
        ["generic"] = new("{title}", "{body}", null, false)
    };

    public static NotificationTemplate Get(string kind) =>
        Templates.TryGetValue(kind ?? "", out var template) ? template : Templates["generic"];

    public static bool IsKnown(string kind) => Templates.ContainsKey(kind ?? "") && !string.Equals(kind, "generic", StringComparison.OrdinalIgnoreCase);

    /// <summary>Replaces {placeholders}. Unknown placeholders become empty; values are trimmed and capped so a template cannot be abused to send long text.</summary>
    public static string Render(string template, IReadOnlyDictionary<string, string>? data) =>
        System.Text.RegularExpressions.Regex.Replace(template, @"\{(\w+)\}", m =>
            data is not null && data.TryGetValue(m.Groups[1].Value, out var v) ? Cap(v?.Trim() ?? "", 300) : "");

    private static string Cap(string text, int max) => text.Length <= max ? text : text[..max];
}
