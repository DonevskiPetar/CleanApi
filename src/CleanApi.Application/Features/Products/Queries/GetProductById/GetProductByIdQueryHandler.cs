using CleanApi.Application.Abstractions.Messaging;
using CleanApi.Application.Abstractions.Persistence;
using CleanApi.Domain.Common;
using CleanApi.Domain.Products;
using Microsoft.EntityFrameworkCore;

namespace CleanApi.Application.Features.Products.Queries.GetProductById;

internal sealed class GetProductByIdQueryHandler(IReadDbContext db)
    : IQueryHandler<GetProductByIdQuery, ProductDto>
{
    public async Task<Result<ProductDto>> Handle(GetProductByIdQuery request, CancellationToken cancellationToken)
    {
        var product = await db.Products
            .Where(p => p.Id == request.Id)
            .ProjectToDto()
            .FirstOrDefaultAsync(cancellationToken);

        return product is null ? ProductErrors.NotFound(request.Id) : product;
    }
}
