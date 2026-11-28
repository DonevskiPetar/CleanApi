using CleanApi.Domain.Products;

namespace CleanApi.Application.Abstractions.Persistence;

/// <summary>
/// The read side, for query handlers: the data as no-tracking queryables. A query handler writes its own LINQ and
/// projects straight into its DTO, so SQL selects only the columns it needs and nothing is tracked or changed.
/// Commands never use this; they load aggregates through repositories and save with <see cref="IUnitOfWork"/>.
/// </summary>
public interface IReadDbContext
{
    IQueryable<Product> Products { get; }
}
