using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CleanApi.Infrastructure.Caching;

/// <summary>Readiness check for the shared L2 cache (Redis). Registered only when Redis is configured.</summary>
internal sealed class DistributedCacheHealthCheck(IDistributedCache cache) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await cache.GetAsync("health-check", cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The app keeps working without Redis (each instance falls back to its L1), so report Degraded, not Unhealthy.
            return HealthCheckResult.Degraded("The distributed cache is unreachable.", ex);
        }
    }
}
