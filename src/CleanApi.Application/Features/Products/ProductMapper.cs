using CleanApi.Domain.Products;
using Riok.Mapperly.Abstractions;

namespace CleanApi.Application.Features.Products;

/// <summary>
/// Compile-time generated mapper (Mapperly): no reflection, and an unmapped property is a build error.
/// Query handlers use the projection, so EF Core translates it to a SELECT of exactly the DTO's columns
/// and never materializes (or tracks) a <see cref="Product"/> aggregate.
/// </summary>
[Mapper]
public static partial class ProductMapper
{
    public static partial IQueryable<ProductDto> ProjectToDto(this IQueryable<Product> products);
}
