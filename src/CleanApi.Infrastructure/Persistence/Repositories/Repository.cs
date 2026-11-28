using CleanApi.Application.Abstractions.Persistence;
using CleanApi.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace CleanApi.Infrastructure.Persistence.Repositories;

/// <summary>
/// Shared write-side plumbing for aggregate repositories. Abstract on purpose: every aggregate gets its own
/// repository, so entities that are not aggregate roots cannot be loaded and saved on their own.
/// </summary>
internal abstract class Repository<TEntity>(AppDbContext dbContext) : IRepository<TEntity>
    where TEntity : Entity
{
    protected AppDbContext DbContext { get; } = dbContext;

    protected DbSet<TEntity> Set => DbContext.Set<TEntity>();

    public async Task<TEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await Set.FindAsync([id], cancellationToken);

    public void Add(TEntity entity) => Set.Add(entity);

    public void Remove(TEntity entity) => Set.Remove(entity);
}
