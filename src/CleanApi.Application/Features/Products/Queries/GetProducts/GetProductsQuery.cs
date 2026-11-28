using CleanApi.Application.Abstractions.Caching;
using CleanApi.Application.Common.Models;

namespace CleanApi.Application.Features.Products.Queries.GetProducts;

public sealed record GetProductsQuery(int Page = 1, int PageSize = 20, string? Search = null)
    : ICachedQuery<PagedResult<ProductDto>>
{
    string ICachedQuery.CacheKey => ProductCacheKeys.List(Page, PageSize);

    IReadOnlyCollection<string> ICachedQuery.CacheTags => [ProductCacheKeys.ListTag];

    // Free-text searches and deep pages go to the database: caching them would let any client create
    // an unbounded number of cache entries.
    bool ICachedQuery.IsCacheable => string.IsNullOrWhiteSpace(Search) && Page <= ProductCacheKeys.MaxCachedPage;
}
