namespace ConsultHub.Logic.Integrations;

public enum IntegrationPriority { High, Recommended, FeatureDependent, Optional, Alternative, Later }

/// <summary>
/// Implemented = code is in this release and switches on when the keys are set.
/// NextRound = planned in the next build round (needs the expert/documents modules).
/// External = infrastructure or process outside the application code (accounts, DNS, contracts).
/// NotPlanned = optional/alternative, not built unless you ask.
/// </summary>
public enum IntegrationStatus { Implemented, NextRound, External, NotPlanned }

public sealed record IntegrationInfo(
    string Id,
    string Category,
    string Name,
    string Purpose,
    IntegrationPriority Priority,
    IntegrationStatus Status,
    string Owner,                       // identity | ai | notifications | billing | web | all | infra | none
    IReadOnlyList<string> ConfigKeys,   // .NET configuration keys that must all be non-empty (Section:Key)
    IReadOnlyList<string> EnvVars,      // names used in the .env file
    string Link,
    string Note = "");

/// <summary>The master list of third-party services ConsultHub can use (from the service inventory), with what each needs.</summary>
public static class IntegrationCatalog
{
    private const string CAI = "AI and intelligent features";
    private const string CAU = "Sign-in, email, SMS and push";
    private const string CHU = "Human counselling and video";
    private const string CPA = "Payments and invoicing";
    private const string CST = "Files, documents and OCR";
    private const string CMA = "Maps and web research";
    private const string CIN = "Hosting and infrastructure";
    private const string CMO = "Monitoring and analytics";
    private const string CSE = "Security and compliance";
    private const string CSU = "Support and operations";

    private static IntegrationInfo I(string id, string cat, string name, string purpose, IntegrationPriority pr, IntegrationStatus st,
        string owner, string[] keys, string[] env, string link, string note = "") =>
        new(id, cat, name, purpose, pr, st, owner, keys, env, link, note);

    private const IntegrationStatus Impl = IntegrationStatus.Implemented;
    private const IntegrationStatus Next = IntegrationStatus.NextRound;
    private const IntegrationStatus Ext = IntegrationStatus.External;
    private const IntegrationStatus NoPlan = IntegrationStatus.NotPlanned;
    private const IntegrationPriority High = IntegrationPriority.High;
    private const IntegrationPriority Rec = IntegrationPriority.Recommended;
    private const IntegrationPriority Feat = IntegrationPriority.FeatureDependent;
    private const IntegrationPriority Opt = IntegrationPriority.Optional;
    private const IntegrationPriority Alt = IntegrationPriority.Alternative;
    private const IntegrationPriority Later = IntegrationPriority.Later;

    public static IReadOnlyList<IntegrationInfo> All { get; } =
    [
        // ---- AI
        I("anthropic", CAI, "Anthropic Claude", "Primary AI counsellor and report writer", High, Impl, "ai", ["Anthropic:ApiKey"], ["ANTHROPIC_API_KEY"], "https://console.anthropic.com", "API key from the Claude Console (separate from a Claude chat subscription)."),
        I("openai", CAI, "OpenAI", "Fallback chat model and embeddings", High, Impl, "ai", ["OpenAI:ApiKey"], ["OPENAI_API_KEY"], "https://platform.openai.com", "Used automatically if Claude fails, and for knowledge-base search."),
        I("voyage", CAI, "Voyage AI", "Alternative embeddings for the knowledge base", Opt, Impl, "ai", ["Voyage:ApiKey"], ["VOYAGE_API_KEY"], "https://www.voyageai.com"),
        I("tavily", CAI, "Tavily", "Live web research for AI answers", Opt, Impl, "ai", ["Tavily:ApiKey"], ["TAVILY_API_KEY"], "https://tavily.com"),
        I("deepgram", CAI, "Deepgram", "Speech to text (voice input)", Feat, Impl, "ai", ["Deepgram:ApiKey"], ["DEEPGRAM_API_KEY"], "https://deepgram.com"),
        I("elevenlabs", CAI, "ElevenLabs", "Natural voice for AI replies", Feat, Impl, "ai", ["ElevenLabs:ApiKey"], ["ELEVENLABS_API_KEY", "ELEVENLABS_VOICE_ID"], "https://elevenlabs.io"),

        // ---- Authentication, email, SMS, push
        I("google-oauth", CAU, "Google sign-in", "Login with Google", High, Impl, "identity", ["Google:ClientId"], ["GOOGLE_CLIENT_ID"], "https://console.cloud.google.com", "Only the Client ID is needed for the sign-in flow used here."),
        I("apple-signin", CAU, "Sign in with Apple", "Login with Apple (required for iOS apps offering social login)", High, Impl, "identity", ["Apple:ClientId"], ["APPLE_CLIENT_ID"], "https://developer.apple.com", "Needs an Apple Developer account and a Services ID. The .p8 key is only needed for a server-side code exchange, which this build does not use."),
        I("facebook-login", CAU, "Facebook login", "Social login", Opt, Impl, "identity", ["Facebook:AppId", "Facebook:AppSecret"], ["FACEBOOK_APP_ID", "FACEBOOK_APP_SECRET"], "https://developers.facebook.com"),
        I("resend", CAU, "Resend", "Verification, reset and transactional email", High, Impl, "identity", ["Email:ApiKey"], ["EMAIL_API_KEY", "EMAIL_FROM"], "https://resend.com", "Verify your sending domain (SPF/DKIM) before launch."),
        I("msg91-otp", CAU, "MSG91 (OTP)", "SMS OTP to verify phone numbers and sign in by phone", High, Impl, "identity", ["Msg91:AuthKey", "Msg91:OtpTemplateId"], ["MSG91_AUTH_KEY", "MSG91_OTP_TEMPLATE_ID"], "https://msg91.com", "India needs DLT registration (sender ID and templates) before SMS delivers."),
        I("msg91-sms", CAU, "MSG91 (notifications)", "Transactional SMS (receipts, reminders)", Rec, Impl, "notifications", ["Msg91:AuthKey", "Msg91:FlowTemplateId"], ["MSG91_AUTH_KEY", "MSG91_FLOW_TEMPLATE_ID"], "https://msg91.com", "Needs a DLT-approved template with two variables."),
        I("fcm", CAU, "Firebase Cloud Messaging", "Push notifications to mobile apps", High, Impl, "notifications", ["Firebase:ProjectId", "Firebase:ClientEmail", "Firebase:PrivateKey"], ["FIREBASE_PROJECT_ID", "FIREBASE_CLIENT_EMAIL", "FIREBASE_PRIVATE_KEY"], "https://console.firebase.google.com", "Server side is built; device registration comes with the mobile apps."),
        I("whatsapp", CAU, "WhatsApp Business", "WhatsApp notifications", Opt, Impl, "notifications", ["WhatsApp:AccessToken", "WhatsApp:PhoneNumberId"], ["WHATSAPP_ACCESS_TOKEN", "WHATSAPP_PHONE_NUMBER_ID", "WHATSAPP_TEMPLATE_NAME"], "https://business.whatsapp.com", "Messages outside a 24-hour chat need Meta-approved templates."),
        I("twilio", CAU, "Twilio", "Alternative SMS provider", Opt, Impl, "notifications", ["Twilio:AccountSid", "Twilio:AuthToken", "Twilio:From"], ["TWILIO_ACCOUNT_SID", "TWILIO_AUTH_TOKEN", "TWILIO_FROM"], "https://www.twilio.com"),

        // ---- Human counselling
        I("daily", CHU, "Daily.co", "Embedded video consultations", High, Next, "none", [], ["DAILY_API_KEY"], "https://www.daily.co", "Built together with the expert marketplace in the next round."),
        I("zoom-sdk", CHU, "Zoom Video SDK", "Alternative video provider", Alt, NoPlan, "none", [], ["ZOOM_SDK_KEY", "ZOOM_SDK_SECRET"], "https://developers.zoom.us"),
        I("twilio-video", CHU, "Twilio Video", "Alternative video provider", Alt, NoPlan, "none", [], [], "https://www.twilio.com/video"),
        I("google-calendar", CHU, "Google Calendar", "Expert availability and calendar sync", High, Next, "none", [], ["GOOGLE_CALENDAR_CLIENT_ID", "GOOGLE_CALENDAR_CLIENT_SECRET"], "https://console.cloud.google.com"),
        I("microsoft-graph", CHU, "Microsoft Graph", "Outlook calendar sync", Opt, NoPlan, "none", [], ["MICROSOFT_CLIENT_ID", "MICROSOFT_CLIENT_SECRET"], "https://entra.microsoft.com"),
        I("calendly", CHU, "Calendly", "External scheduling", Opt, NoPlan, "none", [], [], "https://developer.calendly.com"),

        // ---- Payments
        I("razorpay", CPA, "Razorpay", "Indian payments (checkout, webhook, refunds)", High, Impl, "billing", ["Razorpay:KeyId", "Razorpay:KeySecret", "Razorpay:WebhookSecret"], ["RAZORPAY_KEY_ID", "RAZORPAY_KEY_SECRET", "RAZORPAY_WEBHOOK_SECRET"], "https://razorpay.com", "Live mode needs business KYC approval (can take days)."),
        I("cashfree", CPA, "Cashfree Payments", "Alternative Indian gateway", Alt, Next, "none", [], ["CASHFREE_CLIENT_ID", "CASHFREE_CLIENT_SECRET", "CASHFREE_WEBHOOK_SECRET"], "https://www.cashfree.com"),
        I("stripe", CPA, "Stripe", "International payments", Later, Next, "none", [], ["STRIPE_SECRET_KEY", "STRIPE_WEBHOOK_SECRET"], "https://stripe.com"),
        I("zoho-books", CPA, "Zoho Books", "Accounting and invoicing sync", Opt, NoPlan, "none", [], [], "https://www.zoho.com/books"),
        I("gst-invoicing", CPA, "GST invoicing", "Tax-compliant invoices", High, Next, "none", [], [], "https://www.gst.gov.in", "Needs your GSTIN, legal name, address and HSN/SAC code (business details, not an API key)."),

        // ---- Storage and OCR
        I("azure-blob", CST, "Azure Blob Storage", "Private storage for documents, resumes and photos", High, Next, "none", [], ["AZURE_STORAGE_ACCOUNT", "AZURE_STORAGE_CONTAINER"], "https://portal.azure.com"),
        I("aws-s3", CST, "AWS S3", "Alternative object storage", Alt, Next, "none", [], [], "https://aws.amazon.com/s3"),
        I("azure-doc-intel", CST, "Azure Document Intelligence", "OCR for resumes and certificates", Feat, Next, "none", [], ["AZURE_DOCUMENT_INTELLIGENCE_ENDPOINT", "AZURE_DOCUMENT_INTELLIGENCE_KEY"], "https://azure.microsoft.com/products/ai-services/ai-document-intelligence"),
        I("cloudinary", CST, "Cloudinary", "Image optimisation", Opt, NoPlan, "none", [], [], "https://cloudinary.com"),
        I("clamav", CST, "ClamAV", "Malware scanning of uploads (self-hosted)", Rec, Next, "none", [], ["CLAMAV_HOST"], "https://www.clamav.net"),

        // ---- Maps and search
        I("google-maps", CMA, "Google Maps / Places", "Nearby counselling centres", Feat, NoPlan, "none", [], [], "https://console.cloud.google.com/google/maps-apis", "Not needed for the online-only launch."),
        I("mapbox", CMA, "Mapbox", "Alternative maps", Alt, NoPlan, "none", [], [], "https://www.mapbox.com"),
        I("brave-search", CMA, "Brave Search", "Alternative web research (Tavily is built)", Opt, NoPlan, "none", [], [], "https://brave.com/search/api"),

        // ---- Hosting and infrastructure
        I("azure", CIN, "Microsoft Azure", "Hosting for the backend", High, Ext, "infra", [], [], "https://portal.azure.com"),
        I("supabase", CIN, "Supabase / PostgreSQL", "Production database (PostgreSQL provider is built in)", High, Ext, "infra", [], [], "https://supabase.com", "Database:Provider=PostgreSql with the PostgreSQL connection strings."),
        I("redis", CIN, "Redis", "Caching, queues and rate limits", Rec, Ext, "infra", [], ["REDIS_PASSWORD"], "https://redis.io", "Included in docker-compose."),
        I("cloudflare", CIN, "Cloudflare", "DNS, CDN and WAF", Rec, Ext, "infra", [], [], "https://www.cloudflare.com"),
        I("github", CIN, "GitHub", "Source control and CI/CD", High, Impl, "infra", [], [], "https://github.com", "Workflows for build, test, containers and security scans are in .github/workflows."),
        I("azure-keyvault", CIN, "Azure Key Vault", "Secrets storage", Rec, Impl, "all", ["KeyVault:Uri"], ["AZURE_KEY_VAULT_URI"], "https://learn.microsoft.com/azure/key-vault", "Services read secrets from the vault with a managed identity when the URI is set."),
        I("container-registry", CIN, "Container registry", "Stores deployment images", Rec, Impl, "infra", [], [], "https://ghcr.io", "The CI workflow pushes images to GitHub Container Registry; Azure Container Registry also works."),

        // ---- Monitoring and analytics
        I("sentry", CMO, "Sentry", "Error tracking (backend and web)", High, Impl, "all", ["Sentry:Dsn"], ["SENTRY_DSN", "NEXT_PUBLIC_SENTRY_DSN"], "https://sentry.io"),
        I("appinsights", CMO, "Azure Application Insights", "Performance and diagnostics", High, Impl, "all", ["ApplicationInsights:ConnectionString"], ["APPLICATIONINSIGHTS_CONNECTION_STRING"], "https://portal.azure.com"),
        I("posthog", CMO, "PostHog", "Product analytics", High, Impl, "web", [], ["NEXT_PUBLIC_POSTHOG_KEY", "NEXT_PUBLIC_POSTHOG_HOST"], "https://posthog.com", "Only runs after the visitor accepts analytics cookies."),
        I("ga4", CMO, "Google Analytics 4", "Website analytics", Opt, Impl, "web", [], ["NEXT_PUBLIC_GA_MEASUREMENT_ID"], "https://analytics.google.com", "Only runs after the visitor accepts analytics cookies."),
        I("clarity", CMO, "Microsoft Clarity", "Session recordings and heatmaps", Opt, Impl, "web", [], ["NEXT_PUBLIC_CLARITY_ID"], "https://clarity.microsoft.com", "Chat, forms and documents are masked; runs only after consent."),
        I("betterstack", CMO, "Better Stack", "Log management and uptime", Rec, Ext, "infra", [], ["BETTERSTACK_SOURCE_TOKEN"], "https://betterstack.com", "Ship container logs with its Vector/Docker integration; services log JSON."),
        I("grafana", CMO, "Grafana Cloud (OpenTelemetry)", "Metrics and traces dashboards", Opt, Impl, "all", ["OTEL_EXPORTER_OTLP_ENDPOINT"], ["OTEL_EXPORTER_OTLP_ENDPOINT", "OTEL_EXPORTER_OTLP_HEADERS", "OTEL_EXPORTER_OTLP_PROTOCOL"], "https://grafana.com"),
        I("statuspage", CMO, "Statuspage", "Public status page", Later, NoPlan, "none", [], [], "https://www.atlassian.com/software/statuspage"),

        // ---- Security
        I("turnstile", CSE, "Cloudflare Turnstile", "Bot protection on sign-up, login and password reset", Rec, Impl, "identity", ["Turnstile:SecretKey"], ["TURNSTILE_SECRET_KEY", "NEXT_PUBLIC_TURNSTILE_SITE_KEY"], "https://www.cloudflare.com/products/turnstile"),
        I("cloudflare-waf", CSE, "Cloudflare WAF", "Web application firewall", Rec, Ext, "infra", [], [], "https://www.cloudflare.com"),
        I("hibp", CSE, "Pwned Passwords", "Blocks passwords found in known breaches (no key needed)", Opt, Impl, "identity", [], [], "https://haveibeenpwned.com/Passwords", "On by default; set Security:BlockBreachedPasswords=false to turn off."),
        I("defender", CSE, "Microsoft Defender for Cloud", "Cloud security posture", Rec, Ext, "infra", [], [], "https://www.microsoft.com/security/business/defender-cloud"),
        I("zap", CSE, "OWASP ZAP", "Automated security testing", Rec, Impl, "infra", [], [], "https://owasp.org/www-project-zap", "Weekly baseline scan workflow is included."),
        I("dependency-scan", CSE, "Dependency and code scanning", "Vulnerable dependency and code detection", Rec, Impl, "infra", [], [], "https://docs.github.com/code-security", "Dependabot and CodeQL configuration is included."),
        I("vapt", CSE, "VAPT (penetration test)", "Independent security assessment", High, Ext, "infra", [], [], "https://www.cert-in.org.in", "Required before a serious public launch: hire a CERT-In empanelled auditor."),

        // ---- Support and operations
        I("freshdesk", CSU, "Freshdesk", "Support tickets", Rec, Next, "none", [], ["FRESHDESK_DOMAIN", "FRESHDESK_API_KEY"], "https://www.freshworks.com/freshdesk"),
        I("intercom", CSU, "Intercom", "Live chat", Opt, NoPlan, "none", [], [], "https://www.intercom.com"),
        I("zoho-crm", CSU, "Zoho CRM", "Leads and expert relationships", Opt, NoPlan, "none", [], [], "https://www.zoho.com/crm"),
        I("docusign", CSU, "DocuSign / Zoho Sign", "Expert agreements and e-signatures", Feat, Next, "none", [], [], "https://www.docusign.com"),
    ];

    public static IEnumerable<IntegrationInfo> ForOwner(string owner) =>
        All.Where(i => i.Owner == owner || i.Owner == "all");

    /// <summary>An integration with no keys (for example breached-password checks) is always "configured".</summary>
    public static bool IsConfigured(IntegrationInfo info, Func<string, string?> read) =>
        info.ConfigKeys.Count == 0 || info.ConfigKeys.All(k => !string.IsNullOrWhiteSpace(read(k)));
}
