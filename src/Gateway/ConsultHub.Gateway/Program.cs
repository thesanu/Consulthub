using System.Globalization;
using System.Threading.RateLimiting;
using ConsultHub.Shared.Hosting;
using ConsultHub.Shared.Security;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults("consulthub-gateway");

var config = builder.Configuration;

// ---- CORS: only the configured web origins may call the API from a browser ----
var allowedOrigins = config.GetSection("Cors:Origins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
{
    if (allowedOrigins.Length == 0) return; // no origins configured => no cross-origin access
    policy.WithOrigins(allowedOrigins)
          .AllowAnyHeader()
          .AllowAnyMethod()
          .AllowCredentials()
          .WithExposedHeaders("X-Correlation-Id");
}));

// ---- Real client IP behind Docker/nginx/cloud load balancers ----
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // The gateway sits behind our own reverse proxy / load balancer; restrict KnownProxies in production hosting.
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

// ---- Rate limiting: global per-IP limit plus a stricter "auth" policy used by auth routes ----
var globalPerMinute = config.GetValue("RateLimiting:GlobalPerMinute", 300);
var authPerMinute = config.GetValue("RateLimiting:AuthPerMinute", 20);

static string ClientKey(HttpContext ctx) => ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
        ctx.Request.Path.StartsWithSegments("/health")
            ? RateLimitPartition.GetNoLimiter("health")
            : RateLimitPartition.GetFixedWindowLimiter(ClientKey(ctx), _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = globalPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    options.AddPolicy("auth", ctx => RateLimitPartition.GetFixedWindowLimiter(ClientKey(ctx), _ => new FixedWindowRateLimiterOptions
    {
        PermitLimit = authPerMinute,
        Window = TimeSpan.FromMinutes(1),
        QueueLimit = 0
    }));

    options.OnRejected = (context, _) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter =
                ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }
        return ValueTask.CompletedTask;
    };
});

// ---- JWT validation at the edge (services validate again) ----
builder.Services.AddPlatformJwtAuthentication(config);
// Used by the 'block-internal' route so service-to-service endpoints can never be reached from outside.
builder.Services.AddAuthorizationBuilder().AddPolicy("deny", policy => policy.RequireAssertion(_ => false));

// ---- YARP: routes and clusters come from configuration (appsettings / environment) ----
builder.Services.AddReverseProxy().LoadFromConfig(config.GetSection("ReverseProxy"));

var app = builder.Build();

app.UseForwardedHeaders();
app.UseServiceDefaults();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapServiceEndpoints();
app.MapReverseProxy();

app.Run();

// Exposed so integration tests can use WebApplicationFactory<Program> in later rounds.
public partial class Program;
