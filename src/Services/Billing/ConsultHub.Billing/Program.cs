using ConsultHub.Billing.Data;
using ConsultHub.Billing.Endpoints;
using ConsultHub.Billing.Services;
using ConsultHub.Shared.Hosting;
using ConsultHub.Shared.Platform;
using ConsultHub.Shared.Http;
using ConsultHub.Shared.Security;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults("consulthub-billing");
builder.AddPlatformIntegrations("consulthub-billing");
var config = builder.Configuration;
InternalApiKey.Require(config);

builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownNetworks.Clear();
    o.KnownProxies.Clear();
});
builder.Services.Configure<RazorpayOptions>(config.GetSection("Razorpay"));
builder.Services.Configure<BillingOptions>(config.GetSection("Billing"));
var databaseProvider = config["Database:Provider"] ?? "SqlServer";
var connectionString = config.GetConnectionString(databaseProvider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase) ? "BillingSqlServer" : "BillingPostgreSql")
    ?? throw new InvalidOperationException("ConnectionStrings:BillingSqlServer or ConnectionStrings:BillingPostgreSql is missing.");
builder.Services.AddDbContext<BillingDbContext>(options =>
{
    if (databaseProvider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
        options.UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory_Billing"));
    else if (databaseProvider.Equals("PostgreSql", StringComparison.OrdinalIgnoreCase))
        options.UseNpgsql(connectionString, pg => pg.MigrationsHistoryTable("__EFMigrationsHistory_Billing"));
    else throw new InvalidOperationException($"Unsupported Database:Provider '{databaseProvider}'. Use SqlServer or PostgreSql.");
});
builder.Services.AddSingleton(TimeProvider.System);

// Real Razorpay when keys are configured, otherwise a mock gateway (only usable when Billing:AllowMockPayments=true).
if (!string.IsNullOrWhiteSpace(config["Razorpay:KeyId"]) && !string.IsNullOrWhiteSpace(config["Razorpay:KeySecret"]))
    builder.Services.AddHttpClient<IPaymentGateway, RazorpayGateway>();
else
    builder.Services.AddSingleton<IPaymentGateway, MockGateway>();

builder.Services.AddScoped<BillingService>();
builder.Services.AddNotifyClient(config);
builder.Services.AddPlatformJwtAuthentication(config);
builder.Services.AddHealthChecks().AddCheck<DbReadyCheck>("database", tags: [ServiceDefaults.ReadyTag]);

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<BillingDbContext>();
    var mode = config["Database:Mode"] ?? "Migrate";
    if (mode.Equals("Migrate", StringComparison.OrdinalIgnoreCase)) await db.Database.MigrateAsync();
    else if (!mode.Equals("None", StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException($"Unsupported Database:Mode '{mode}'. Use Migrate or None.");
    await PlanSeeder.SeedAsync(db);
}

app.UseForwardedHeaders();
app.UseServiceDefaults();
app.UseAuthentication();
app.UseAuthorization();
app.MapServiceEndpoints();
app.MapBillingEndpoints();
app.MapIntegrationStatus("billing");
app.Run();

public sealed class DbReadyCheck(BillingDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try { return await db.Database.CanConnectAsync(ct) ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("Cannot connect to the billing database."); }
        catch (Exception ex) { return HealthCheckResult.Unhealthy("Billing database check failed.", ex); }
    }
}

public partial class Program;
