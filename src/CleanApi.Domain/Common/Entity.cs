namespace CleanApi.Domain.Common;

/// <summary>
/// Base class for all entities. The audit fields and <see cref="Version"/> are maintained by the persistence layer,
/// so they have no public setters.
/// </summary>
public abstract class Entity
{
    public Guid Id { get; protected init; } = Guid.CreateVersion7();

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime? UpdatedAtUtc { get; private set; }

    /// <summary>
    /// Optimistic concurrency version: 1 when created, incremented on every saved change.
    /// A save based on an outdated version fails instead of overwriting someone else's change.
    /// </summary>
    public int Version { get; private set; }
}
