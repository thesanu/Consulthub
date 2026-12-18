namespace ConsultHub.Logic.Ai;

/// <summary>
/// First line of defence: messages that look like a personal crisis never go to the career-guidance model.
/// The user gets a caring fixed reply with help options instead. This is a keyword screen, not a clinical tool.
/// </summary>
public static class SafetyFilter
{
    private static readonly string[] Phrases =
    [
        "kill myself", "end my life", "take my own life", "want to die", "wanna die", "suicidal",
        "hurt myself", "self harm", "self-harm", "don't want to live", "do not want to live",
        "no reason to live", "end it all", "better off dead"
    ];

    public static bool IsCrisis(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        var normalized = text.ToLowerInvariant().Replace('\u2019', '\'');
        return Phrases.Any(normalized.Contains);
    }

    // Verify the helpline numbers for your launch regions before going live.
    public const string CrisisReply =
        "I'm really sorry you're going through this. What you're feeling matters, and you deserve support from a real person right now.\n\n" +
        "- If you are in immediate danger, call your local emergency number now.\n" +
        "- In India, Tele-MANAS offers free, confidential support at **14416** (24x7).\n" +
        "- Please also reach out to someone you trust: a family member, friend, teacher or doctor.\n\n" +
        "I'm an AI guidance assistant, so I can't provide crisis support. When you feel ready, I'm happy to continue with your career or study questions.";
}
