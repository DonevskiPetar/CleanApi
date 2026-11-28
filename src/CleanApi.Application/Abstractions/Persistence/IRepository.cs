using CleanApi.Domain.Common;

namespace CleanApi.Application.Abstractions.Persistence;

/// <summary>
/// Write-side repository for an aggregate root: load it (tracked) to change it, add it, or remove it.
/// Changes are persisted by <see cref="IUnitOfWork.SaveChangesAsync"/>. Used by command handlers only;
/// queries read through <see cref="IReadDbContext"/> instead.
/// Each aggregate gets its own derived interface (see <c>IProductRepository</c>).
/// </summary>
public interface IRepository<TEntity>
    where TEntity : Entity
{
    Task<TEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    void Add(TEntity entity);

    void Remove(TEntity entity);
}
