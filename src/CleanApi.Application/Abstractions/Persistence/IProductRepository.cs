using CleanApi.Domain.Products;

namespace CleanApi.Application.Abstractions.Persistence;

/// <summary>Write-side repository for <see cref="Product"/>.</summary>
public interface IProductRepository : IRepository<Product>
{
    /// <summary>
    /// Fast-path uniqueness check that gives a clear error in the common case. The unique index is the real guarantee:
    /// a concurrent insert still surfaces as <see cref="UniqueConstraintViolationException"/> on save.
    /// </summary>
    Task<bool> NameExistsAsync(string name, Guid? excludeId = null, CancellationToken cancellationToken = default);
}
