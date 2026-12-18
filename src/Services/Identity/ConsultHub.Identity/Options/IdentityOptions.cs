namespace ConsultHub.Identity.Options;

public sealed class AppOptions
{
    /// <summary>Public URL of the web app; used to build links in emails.</summary>
    public string WebBaseUrl { get; set; } = "http://localhost:3000";
    public bool RequireVerifiedEmail { get; set; } = true;
    public int MaxFailedLogins { get; set; } = 5;
    public int LockoutMinutes { get; set; } = 15;
    public int VerificationTokenHours { get; set; } = 24;
    public int ResetTokenMinutes { get; set; } = 60;
    /// <summary>
    /// A refresh token replayed within this many seconds of being rotated is rejected without ending every session
    /// (two browser requests refreshing at once). Replays after that are treated as theft.
    /// </summary>
    public int ReuseGraceSeconds { get; set; } = 10;
}

public sealed class EmailOptions
{
    /// <summary>Resend API key. When empty, emails are written to the log instead of being sent (development).</summary>
    public string ApiKey { get; set; } = string.Empty;
    public string From { get; set; } = "ConsultHub <onboarding@resend.dev>";
}

public sealed class GoogleOptions
{
    public string ClientId { get; set; } = string.Empty;
}

public sealed class SeedOptions
{
    public string AdminEmail { get; set; } = string.Empty;
    public string AdminPassword { get; set; } = string.Empty;
    public string AdminName { get; set; } = string.Empty;
}

public sealed class TurnstileOptions
{
    /// <summary>Cloudflare Turnstile secret key. When empty, the bot check is skipped.</summary>
    public string SecretKey { get; set; } = string.Empty;
}

public sealed class Msg91Options
{
    public string AuthKey { get; set; } = string.Empty;
    public string OtpTemplateId { get; set; } = string.Empty;
    public int OtpExpiryMinutes { get; set; } = 10;
}

public sealed class AppleOptions
{
    /// <summary>The Services ID (web) or bundle ID (iOS app) that the identity token is issued for.</summary>
    public string ClientId { get; set; } = string.Empty;
}

public sealed class FacebookOptions
{
    public string AppId { get; set; } = string.Empty;
    public string AppSecret { get; set; } = string.Empty;
}

public sealed class SecurityOptions
{
    public bool BlockBreachedPasswords { get; set; } = true;
    public int PhoneMinSecondsBetweenSends { get; set; } = 30;
    public int PhoneMaxSendsPerHour { get; set; } = 5;
}
