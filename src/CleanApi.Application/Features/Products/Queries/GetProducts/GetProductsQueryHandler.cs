using CleanApi.Application.Abstractions.Messaging;
using CleanApi.Application.Abstractions.Persistence;
using CleanApi.Application.Common.Models;
using CleanApi.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace CleanApi.Application.Features.Products.Queries.GetProducts;

internal sealed class GetProductsQueryHandler(IReadDbContext db)
    : IQueryHandler<GetProductsQuery, PagedResult<ProductDto>>
{
    public async Task<Result<PagedResult<ProductDto>>> Handle(
        GetProductsQuery request, CancellationToken cancellationToken)
    {
        var products = db.Products;

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            products = products.Where(p => p.Name.Contains(search));
        }

        var totalCount = await products.CountAsync(cancellationToken);

        var items = await products
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id) // names are unique today; the tiebreaker keeps paging stable if that ever changes
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ProjectToDto()
            .ToListAsync(cancellationToken);

        return new PagedResult<ProductDto>(items, request.Page, request.PageSize, totalCount);
    }
}
