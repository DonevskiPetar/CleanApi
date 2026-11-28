using CleanApi.Application.Abstractions.Persistence;
using CleanApi.Domain.Products;
using Microsoft.EntityFrameworkCore;

namespace CleanApi.Infrastructure.Persistence.Repositories;

internal sealed class ProductRepository(AppDbContext dbContext) : Repository<Product>(dbContext), IProductRepository
{
    public Task<bool> NameExistsAsync(string name, Guid? excludeId = null, CancellationToken cancellationToken = default) =>
        Set.AnyAsync(p => p.Name == name && (excludeId == null || p.Id != excludeId), cancellationToken);
}
