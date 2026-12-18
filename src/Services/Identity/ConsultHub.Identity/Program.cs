using ConsultHub.Identity.Data;
using ConsultHub.Identity.Domain;
using ConsultHub.Identity.Endpoints;
using ConsultHub.Identity.Options;
using ConsultHub.Identity.Services;
using ConsultHub.Shared.Hosting;
using ConsultHub.Shared.Http;
using ConsultHub.Shared.Platform;
using ConsultHub.Shared.Security;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults("consulthub-identity");
builder.AddPlatformIntegrations("consulthub-identity");

var config = builder.Configuration;

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.Configure<AppOptions>(config.GetSection("App"));
builder.Services.Configure<EmailOptions>(config.GetSection("Email"));
builder.Services.Configure<GoogleOptions>(config.GetSection("Google"));
builder.Services.Configure<SeedOptions>(config.GetSection("Seed"));
builder.Services.Configure<TurnstileOptions>(config.GetSection("Turnstile"));
builder.Services.Configure<Msg91Options>(config.GetSection("Msg91"));
builder.Services.Configure<AppleOptions>(config.GetSection("Apple"));
builder.Services.Configure<FacebookOptions>(config.GetSection("Facebook"));
builder.Services.Configure<SecurityOptions>(config.GetSection("Security"));
InternalApiKey.Require(config);

var databaseProvider = config["Database:Provider"] ?? "SqlServer";
var connectionString = config.GetConnectionString(databaseProvider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase) ? "IdentitySqlServer" : "IdentityPostgreSql")
    ?? throw new InvalidOperationException("ConnectionStrings:IdentitySqlServer or ConnectionStrings:IdentityPostgreSql is missing.");
builder.Services.AddDbContext<IdentityDbContext>(options =>
{
    if (databaseProvider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
        options.UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory_Identity"));
    else if (databaseProvider.Equals("PostgreSql", StringComparison.OrdinalIgnoreCase))
        options.UseNpgsql(connectionString, pg => pg.MigrationsHistoryTable("__EFMigrationsHistory_Identity"));
    else throw new InvalidOperationException($"Unsupported Database:Provider '{databaseProvider}'. Use SqlServer or PostgreSql.");
});

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton<IGoogleTokenVerifier, GoogleTokenVerifier>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddMemoryCache();
builder.Services.AddNotifyClient(config);
builder.Services.AddHttpClient<ITurnstileVerifier, TurnstileVerifier>(c => c.Timeout = TimeSpan.FromSeconds(5));
builder.Services.AddHttpClient<IPasswordBreachChecker, PasswordBreachChecker>(c => c.Timeout = TimeSpan.FromSeconds(3));
builder.Services.AddHttpClient<IAppleTokenVerifier, AppleTokenVerifier>(c => c.Timeout = TimeSpan.FromSeconds(8));
builder.Services.AddHttpClient<IFacebookTokenVerifier, FacebookTokenVerifier>(c => c.Timeout = TimeSpan.FromSeconds(8));
// Real SMS when MSG91 is configured, otherwise a development sender that logs the code.
if (!string.IsNullOrWhiteSpace(config["Msg91:AuthKey"]) && !string.IsNullOrWhiteSpace(config["Msg91:OtpTemplateId"]))
    builder.Services.AddHttpClient<IOtpSender, Msg91OtpSender>(c => c.Timeout = TimeSpan.FromSeconds(10));
else
    builder.Services.AddSingleton<IOtpSender, DevOtpSender>();

// Real emails need Email:ApiKey (Resend). Without it, emails are written to the log so development works with no accounts.
if (!string.IsNullOrWhiteSpace(config["Email:ApiKey"]))
    builder.Services.AddHttpClient<IEmailSender, ResendEmailSender>();
else
    builder.Services.AddSingleton<IEmailSender, LogEmailSender>();

builder.Services.AddPlatformJwtAuthentication(config);
builder.Services.AddHealthChecks().AddCheck<DbReadyCheck>("database", tags: [ServiceDefaults.ReadyTag]);

var app = builder.Build();

await DbInitializer.InitializeAsync(app.Services);

app.UseForwardedHeaders();
app.UseServiceDefaults();
app.UseAuthentication();
app.UseAuthorization();

app.MapServiceEndpoints();
app.MapAuthEndpoints();
app.MapIntegrationStatus("identity");
app.MapAdminEndpoints();

app.Run();

// Exposed for WebApplicationFactory<Program> in the integration tests.
public partial class Program;
