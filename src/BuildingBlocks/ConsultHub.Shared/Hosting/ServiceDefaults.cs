using System.Reflection;
using ConsultHub.Shared.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ConsultHub.Shared.Hosting;

public sealed record ServiceInfo(string Name, string Version);

/// <summary>
/// One-line setup shared by every service (gateway included):
/// structured logging, problem-details errors, correlation ids and health endpoints.
/// </summary>
public static class ServiceDefaults
{
    public const string LiveTag = "live";
    public const string ReadyTag = "ready";

    public static WebApplicationBuilder AddServiceDefaults(this WebApplicationBuilder builder, string serviceName)
    {
        // Secrets and machine-specific settings (database logins, API keys) go in appsettings.Local.json, which is
        // git-ignored. Environment variables are added again afterwards so they still take priority.
        builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);
        builder.Configuration.AddEnvironmentVariables();

        var version = Assembly.GetEntryAssembly()?
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
        builder.Services.AddSingleton(new ServiceInfo(serviceName, version));

        // Readable logs while developing, one JSON object per line everywhere else.
        builder.Logging.ClearProviders();
        if (builder.Environment.IsDevelopment())
        {
            builder.Logging.AddSimpleConsole(o => { o.SingleLine = true; o.IncludeScopes = true; o.TimestampFormat = "HH:mm:ss "; });
        }
        else
        {
            builder.Logging.AddJsonConsole(o =>
            {
                o.IncludeScopes = true;
                o.UseUtcTimestamp = true;
                o.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
            });
        }

        builder.Services.AddProblemDetails(options =>
        {
            options.CustomizeProblemDetails = context =>
            {
                var http = context.HttpContext;
                context.ProblemDetails.Extensions["traceId"] = http.TraceIdentifier;
                if (http.Items.TryGetValue(CorrelationIdMiddleware.ItemKey, out var id))
                    context.ProblemDetails.Extensions["correlationId"] = id;
            };
        });
        builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

        // "live" = process is up. Services add database/broker checks tagged "ready" in later rounds.
        builder.Services.AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy(), tags: [LiveTag]);

        return builder;
    }

    /// <summary>Call first in the pipeline (after forwarded headers).</summary>
    public static WebApplication UseServiceDefaults(this WebApplication app)
    {
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseExceptionHandler();
        app.UseStatusCodePages(); // empty 4xx/5xx bodies become problem+json
        return app;
    }

    public static WebApplication MapServiceEndpoints(this WebApplication app)
    {
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = r => r.Tags.Contains(LiveTag) });
        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = r => r.Tags.Contains(ReadyTag) || r.Tags.Contains(LiveTag) });
        app.MapGet("/info", (ServiceInfo info, IHostEnvironment env) =>
            Results.Ok(new { service = info.Name, version = info.Version, environment = env.EnvironmentName }));
        return app;
    }

    /// <summary>
    /// Internal endpoint listing which integrations owned by this service are configured (never returns values).
    /// The Core service aggregates these for the admin "Integrations" page.
    /// </summary>
    public static WebApplication MapIntegrationStatus(this WebApplication app, string owner)
    {
        app.MapGet("/internal/integrations", (IConfiguration config) =>
            Results.Ok(ConsultHub.Logic.Integrations.IntegrationCatalog.ForOwner(owner)
                .Select(i => new { id = i.Id, configured = ConsultHub.Logic.Integrations.IntegrationCatalog.IsConfigured(i, k => config[k]) })))
            .RequireInternalKey();
        return app;
    }
}
