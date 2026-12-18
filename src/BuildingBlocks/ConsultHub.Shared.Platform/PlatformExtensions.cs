using Azure.Identity;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace ConsultHub.Shared.Platform;

/// <summary>
/// Optional production integrations that switch on purely from configuration:
///   KeyVault:Uri                              Azure Key Vault secrets (managed identity); secret "Anthropic--ApiKey" = Anthropic:ApiKey
///   Sentry:Dsn                                error tracking
///   ApplicationInsights:ConnectionString      Azure Application Insights
///   OTEL_EXPORTER_OTLP_ENDPOINT               OpenTelemetry traces and metrics (Grafana Cloud, Better Stack, any OTLP collector)
/// Call right after CreateBuilder so that Key Vault values are visible to everything that reads configuration later.
/// </summary>
public static class PlatformExtensions
{
    public static WebApplicationBuilder AddPlatformIntegrations(this WebApplicationBuilder builder, string serviceName)
    {
        var config = builder.Configuration;

        var vault = config["KeyVault:Uri"];
        if (!string.IsNullOrWhiteSpace(vault))
            config.AddAzureKeyVault(new Uri(vault), new DefaultAzureCredential());

        var sentryDsn = config["Sentry:Dsn"];
        if (!string.IsNullOrWhiteSpace(sentryDsn))
        {
            builder.WebHost.UseSentry(options =>
            {
                options.Dsn = sentryDsn;
                options.Environment = builder.Environment.EnvironmentName;
                options.Release = config["Sentry:Release"];
                options.SendDefaultPii = false; // never attach IP addresses, cookies or user details automatically
                options.TracesSampleRate = config.GetValue("Sentry:TracesSampleRate", 0.1);
                options.SetBeforeSend((evt, _) =>
                {
                    evt.SetTag("service", serviceName);
                    evt.Request.Cookies = null;
                    evt.Request.Headers.Remove("Authorization");
                    evt.Request.Headers.Remove("X-Internal-Key");
                    return evt;
                });
            });
        }

        var appInsights = config["ApplicationInsights:ConnectionString"] ?? config["APPLICATIONINSIGHTS_CONNECTION_STRING"];
        if (!string.IsNullOrWhiteSpace(appInsights))
            builder.Services.AddApplicationInsightsTelemetry(o => o.ConnectionString = appInsights);

        if (!string.IsNullOrWhiteSpace(config["OTEL_EXPORTER_OTLP_ENDPOINT"]))
        {
            builder.Services.AddOpenTelemetry()
                .ConfigureResource(r => r.AddService(serviceName))
                .WithTracing(t => t.AddAspNetCoreInstrumentation().AddHttpClientInstrumentation().AddOtlpExporter())
                .WithMetrics(m => m.AddAspNetCoreInstrumentation().AddHttpClientInstrumentation().AddOtlpExporter());
        }

        return builder;
    }
}
