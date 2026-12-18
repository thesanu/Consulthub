using ConsultHub.Core.Data;
using ConsultHub.Core.Endpoints;
using ConsultHub.Core.Services;
using ConsultHub.Shared.Hosting;
using ConsultHub.Shared.Platform;
using ConsultHub.Shared.Http;
using ConsultHub.Shared.Security;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults("consulthub-core");
builder.AddPlatformIntegrations("consulthub-core");
var config = builder.Configuration;
InternalApiKey.Require(config);

builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownNetworks.Clear();
    o.KnownProxies.Clear();
});
var databaseProvider = config["Database:Provider"] ?? "SqlServer";
var connectionString = config.GetConnectionString(databaseProvider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase) ? "CoreSqlServer" : "CorePostgreSql")
    ?? throw new InvalidOperationException("ConnectionStrings:CoreSqlServer or ConnectionStrings:CorePostgreSql is missing.");
builder.Services.AddDbContext<CoreDbContext>(options =>
{
    if (databaseProvider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
        options.UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory_Core"));
    else if (databaseProvider.Equals("PostgreSql", StringComparison.OrdinalIgnoreCase))
        options.UseNpgsql(connectionString, pg => pg.MigrationsHistoryTable("__EFMigrationsHistory_Core"));
    else throw new InvalidOperationException($"Unsupported Database:Provider '{databaseProvider}'. Use SqlServer or PostgreSql.");
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<CoreService>();
builder.Services.AddScoped<IntegrationsService>();
builder.Services.AddHttpClient("integrations", c => c.Timeout = TimeSpan.FromSeconds(3));
builder.Services.AddPlatformJwtAuthentication(config);
builder.Services.AddHealthChecks().AddCheck<DbReadyCheck>("database", tags: [ServiceDefaults.ReadyTag]);

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<CoreDbContext>();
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
app.MapCoreEndpoints();
app.Run();

public sealed class DbReadyCheck(CoreDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try { return await db.Database.CanConnectAsync(ct) ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("Cannot connect to the core database."); }
        catch (Exception ex) { return HealthCheckResult.Unhealthy("Core database check failed.", ex); }
    }
}

public partial class Program;
