using ConsultHub.Ai.Data;
using ConsultHub.Ai.Endpoints;
using ConsultHub.Ai.Services;
using ConsultHub.Shared.Hosting;
using ConsultHub.Shared.Platform;
using ConsultHub.Shared.Http;
using ConsultHub.Shared.Security;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults("consulthub-ai");
builder.AddPlatformIntegrations("consulthub-ai");
var config = builder.Configuration;
var internalKey = InternalApiKey.Require(config);

builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownNetworks.Clear();
    o.KnownProxies.Clear();
});
builder.Services.Configure<AnthropicOptions>(config.GetSection("Anthropic"));
builder.Services.Configure<OpenAiOptions>(config.GetSection("OpenAI"));
builder.Services.Configure<VoyageOptions>(config.GetSection("Voyage"));
builder.Services.Configure<TavilyOptions>(config.GetSection("Tavily"));
builder.Services.Configure<DeepgramOptions>(config.GetSection("Deepgram"));
builder.Services.Configure<ElevenLabsOptions>(config.GetSection("ElevenLabs"));
var databaseProvider = config["Database:Provider"] ?? "SqlServer";
var connectionString = config.GetConnectionString(databaseProvider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase) ? "AiSqlServer" : "AiPostgreSql")
    ?? throw new InvalidOperationException("ConnectionStrings:AiSqlServer or ConnectionStrings:AiPostgreSql is missing.");
builder.Services.AddDbContext<AiDbContext>(options =>
{
    if (databaseProvider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
        options.UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory_Ai"));
    else if (databaseProvider.Equals("PostgreSql", StringComparison.OrdinalIgnoreCase))
        options.UseNpgsql(connectionString, pg => pg.MigrationsHistoryTable("__EFMigrationsHistory_Ai"));
    else throw new InvalidOperationException($"Unsupported Database:Provider '{databaseProvider}'. Use SqlServer or PostgreSql.");
});
builder.Services.AddSingleton(TimeProvider.System);

// Chat providers, tried in the order given by Ai:Providers (default anthropic, openai). Only providers with a key are used;
// with none configured the clearly-labelled demo model answers so everything can be tried without keys.
builder.Services.AddHttpClient<AnthropicChatModel>(c => c.Timeout = TimeSpan.FromMinutes(3));
builder.Services.AddHttpClient<OpenAiChatModel>(c => c.Timeout = TimeSpan.FromMinutes(3));
builder.Services.AddSingleton<MockChatModel>();
builder.Services.AddScoped<IChatModel>(sp =>
{
    var order = config.GetSection("Ai:Providers").Get<string[]>() ?? ["anthropic", "openai"];
    var chain = new List<(string Name, IChatModel Model)>();
    foreach (var name in order)
    {
        if (name.Equals("anthropic", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(config["Anthropic:ApiKey"]))
            chain.Add(("anthropic", sp.GetRequiredService<AnthropicChatModel>()));
        else if (name.Equals("openai", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(config["OpenAI:ApiKey"]))
            chain.Add(("openai", sp.GetRequiredService<OpenAiChatModel>()));
    }
    return chain.Count switch
    {
        0 => sp.GetRequiredService<MockChatModel>(),
        1 => chain[0].Model,
        _ => new FallbackChatModel(chain, sp.GetRequiredService<ILogger<FallbackChatModel>>())
    };
});
builder.Services.AddHttpClient<EmbeddingService>(c => c.Timeout = TimeSpan.FromSeconds(30));
builder.Services.AddHttpClient<TavilySearch>(c => c.Timeout = TimeSpan.FromSeconds(10));
builder.Services.AddHttpClient<SpeechService>(c => c.Timeout = TimeSpan.FromSeconds(60));
builder.Services.AddScoped<KnowledgeService>();

builder.Services.AddHttpClient<BillingClient>(c =>
{
    c.BaseAddress = new Uri(config["Services:Billing"] ?? "http://billing:8080/");
    c.DefaultRequestHeaders.Add(InternalApiKey.HeaderName, internalKey);
    c.Timeout = TimeSpan.FromSeconds(5);
});
builder.Services.AddHttpClient<CoreClient>(c =>
{
    c.BaseAddress = new Uri(config["Services:Core"] ?? "http://core:8080/");
    c.DefaultRequestHeaders.Add(InternalApiKey.HeaderName, internalKey);
    c.Timeout = TimeSpan.FromSeconds(5);
});

builder.Services.AddScoped<ChatService>();
builder.Services.AddPlatformJwtAuthentication(config);
builder.Services.AddHealthChecks().AddCheck<DbReadyCheck>("database", tags: [ServiceDefaults.ReadyTag]);

var app = builder.Build();

if (string.IsNullOrWhiteSpace(config["Anthropic:ApiKey"]) && string.IsNullOrWhiteSpace(config["OpenAI:ApiKey"]))
    app.Logger.LogWarning("No AI provider key is set (Anthropic or OpenAI): running in DEMO mode with canned AI replies.");

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();
    var mode = config["Database:Mode"] ?? "Migrate";
    if (mode.Equals("Migrate", StringComparison.OrdinalIgnoreCase)) await db.Database.MigrateAsync();
    else if (!mode.Equals("None", StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException($"Unsupported Database:Mode '{mode}'. Use Migrate or None.");
}

app.UseForwardedHeaders();
app.UseServiceDefaults();
app.UseAuthentication();
app.UseAuthorization();
app.MapServiceEndpoints();
app.MapAiEndpoints();
app.MapIntegrationStatus("ai");
app.Run();

public sealed class DbReadyCheck(AiDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try { return await db.Database.CanConnectAsync(ct) ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("Cannot connect to the AI database."); }
        catch (Exception ex) { return HealthCheckResult.Unhealthy("AI database check failed.", ex); }
    }
}

public partial class Program;
