using CleanApi.Application.Features.Products;
using CleanApi.Domain.Products;

namespace CleanApi.Application.UnitTests.Features.Products;

public sealed class ProductMapperTests
{
    [Fact]
    public void ProjectToDto_MapsAllProperties()
    {
        var product = Product.Create("Keyboard", "Mechanical", 89.99m).Value;

        var dto = new[] { product }.AsQueryable().ProjectToDto().Single();

        Assert.Equal(
            new ProductDto(product.Id, "Keyboard", "Mechanical", 89.99m, product.CreatedAtUtc, product.UpdatedAtUtc, product.Version),
            dto);
    }

    [Fact]
    public void ProjectToDto_IsATranslatableExpression()
    {
        // EF Core can only translate a projection it can inspect: a Select over an expression tree, not a compiled delegate.
        var query = Array.Empty<Product>().AsQueryable().ProjectToDto();

        Assert.Contains("Select", query.Expression.ToString(), StringComparison.Ordinal);
    }
}
