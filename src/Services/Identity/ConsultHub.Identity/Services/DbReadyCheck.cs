using ConsultHub.Identity.Data;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ConsultHub.Identity.Services;

public sealed class DbReadyCheck(IdentityDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            return await db.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("Cannot connect to the identity database.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Identity database check failed.", ex);
        }
    }
}
