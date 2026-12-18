using ConsultHub.Notifications.Data;
using ConsultHub.Notifications.Endpoints;
using ConsultHub.Notifications.Services;
using ConsultHub.Shared.Hosting;
using ConsultHub.Shared.Http;
using ConsultHub.Shared.Platform;
using ConsultHub.Shared.Security;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults("consulthub-notifications");
builder.AddPlatformIntegrations("consulthub-notifications");
var config = builder.Configuration;
var internalKey = InternalApiKey.Require(config);

builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownNetworks.Clear();
    o.KnownProxies.Clear();
});
var databaseProvider = config["Database:Provider"] ?? "SqlServer";
var connectionString = config.GetConnectionString(databaseProvider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase) ? "NotificationsSqlServer" : "NotificationsPostgreSql")
    ?? throw new InvalidOperationException("ConnectionStrings:NotificationsSqlServer or ConnectionStrings:NotificationsPostgreSql is missing.");
builder.Services.AddDbContext<NotificationsDbContext>(options =>
{
    if (databaseProvider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
        options.UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory_Notifications"));
    else if (databaseProvider.Equals("PostgreSql", StringComparison.OrdinalIgnoreCase))
        options.UseNpgsql(connectionString, pg => pg.MigrationsHistoryTable("__EFMigrationsHistory_Notifications"));
    else throw new InvalidOperationException($"Unsupported Database:Provider '{databaseProvider}'. Use SqlServer or PostgreSql.");
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddMemoryCache();

builder.Services.Configure<EmailOptions>(config.GetSection("Email"));
builder.Services.Configure<Msg91Options>(config.GetSection("Msg91"));
builder.Services.Configure<TwilioOptions>(config.GetSection("Twilio"));
builder.Services.Configure<FirebaseOptions>(config.GetSection("Firebase"));
builder.Services.Configure<WhatsAppOptions>(config.GetSection("WhatsApp"));
builder.Services.AddHttpClient<EmailChannel>(c => c.Timeout = TimeSpan.FromSeconds(15));
builder.Services.AddHttpClient<SmsChannel>(c => c.Timeout = TimeSpan.FromSeconds(15));
builder.Services.AddHttpClient<PushChannel>(c => c.Timeout = TimeSpan.FromSeconds(20));
builder.Services.AddHttpClient<WhatsAppChannel>(c => c.Timeout = TimeSpan.FromSeconds(15));
builder.Services.AddTransient<INotificationChannel>(sp => sp.GetRequiredService<EmailChannel>());
builder.Services.AddTransient<INotificationChannel>(sp => sp.GetRequiredService<SmsChannel>());
builder.Services.AddTransient<INotificationChannel>(sp => sp.GetRequiredService<PushChannel>());
builder.Services.AddTransient<INotificationChannel>(sp => sp.GetRequiredService<WhatsAppChannel>());
builder.Services.AddHttpClient<IdentityClient>(c =>
{
    c.BaseAddress = new Uri(config["Services:Identity"] ?? "http://identity:8080/");
    c.DefaultRequestHeaders.Add(InternalApiKey.HeaderName, internalKey);
    c.Timeout = TimeSpan.FromSeconds(5);
});

builder.Services.AddSingleton<NotificationQueue>();
builder.Services.AddHostedService<NotificationWorker>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddPlatformJwtAuthentication(config);
builder.Services.AddHealthChecks().AddCheck<DbReadyCheck>("database", tags: [ServiceDefaults.ReadyTag]);

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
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
app.MapNotificationEndpoints();
app.MapIntegrationStatus("notifications");
app.Run();

public sealed class DbReadyCheck(NotificationsDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try { return await db.Database.CanConnectAsync(ct) ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("Cannot connect to the notifications database."); }
        catch (Exception ex) { return HealthCheckResult.Unhealthy("Notifications database check failed.", ex); }
    }
}

public partial class Program;
