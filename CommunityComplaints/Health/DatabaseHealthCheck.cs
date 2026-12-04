using CommunityComplaints.Models;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CommunityComplaints.Health;

/// <summary>
/// Reports the app as Unhealthy when it cannot reach its SQL Server database.
/// Used by GET /health, which the deploy smoke test and any uptime monitor can call.
/// </summary>
public sealed class DatabaseHealthCheck(AppDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            return await db.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy("The database answers.")
                : HealthCheckResult.Unhealthy("Cannot connect to the database.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Cannot connect to the database.", ex);
        }
    }
}
