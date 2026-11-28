namespace CleanApi.Infrastructure.Caching;

/// <summary>Settings bound from the <c>Caching</c> configuration section.</summary>
public sealed class CachingOptions
{
    public const string SectionName = "Caching";

    /// <summary>Default time to live in the distributed (Redis) cache.</summary>
    public TimeSpan DefaultExpiration { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Time to live in each instance's in-memory cache. Keep it short when running several instances:
    /// tag invalidation reaches Redis and the local instance, but other instances keep their in-memory copy until it expires.
    /// </summary>
    public TimeSpan LocalExpiration { get; init; } = TimeSpan.FromMinutes(1);

    /// <summary>Prefix for every Redis key, so several apps or environments can share one Redis.</summary>
    public string InstanceName { get; init; } = "CleanApi:";

    /// <summary>
    /// Version of the cached data's shape, part of every Redis key (<c>CleanApi:v1:...</c>).
    /// Increase it when you deploy a change to a cached type (e.g. a renamed or added property on a DTO):
    /// the new code then starts on fresh keys instead of reading JSON written by the old code.
    /// The in-memory L1 needs no versioning; it starts empty with every deployment.
    /// </summary>
    public int Version { get; init; } = 1;

    /// <summary>The full Redis key prefix: <see cref="InstanceName"/> followed by <see cref="Version"/>.</summary>
    public string KeyPrefix => $"{InstanceName}v{Version}:";
}
