using CleanApi.Domain.Products;

namespace CleanApi.Domain.UnitTests.Products;

public sealed class ProductTests
{
    [Fact]
    public void Create_SetsPropertiesAndGeneratesId()
    {
        var product = Product.Create("Keyboard", "Mechanical", 89.99m).Value;

        Assert.NotEqual(Guid.Empty, product.Id);
        Assert.Equal("Keyboard", product.Name);
        Assert.Equal("Mechanical", product.Description);
        Assert.Equal(89.99m, product.Price);
    }

    [Fact]
    public void Create_GeneratesUniqueIds()
    {
        var first = Product.Create("A", null, 1m).Value;
        var second = Product.Create("B", null, 1m).Value;

        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void Create_AcceptsTheLimits()
    {
        var result = Product.Create(
            new string('n', Product.NameMaxLength), new string('d', Product.DescriptionMaxLength), 9_999_999_999_999_999.99m);

        Assert.True(result.IsSuccess);
    }

    public static TheoryData<string, string?, decimal, string> InvalidProducts => new()
    {
        { "", null, 1m, "Products.NameRequired" },
        { "   ", null, 1m, "Products.NameRequired" },
        { new string('n', Product.NameMaxLength + 1), null, 1m, "Products.NameTooLong" },
        { "Keyboard", new string('d', Product.DescriptionMaxLength + 1), 1m, "Products.DescriptionTooLong" },
        { "Keyboard", null, -0.01m, "Products.PriceNegative" },
        { "Keyboard", null, 1.005m, "Products.PriceOutOfRange" },
        { "Keyboard", null, 10_000_000_000_000_000m, "Products.PriceOutOfRange" },
    };

    [Theory]
    [MemberData(nameof(InvalidProducts))]
    public void Create_WithInvalidValues_FailsWithTheMatchingError(
        string name, string? description, decimal price, string expectedCode)
    {
        var result = Product.Create(name, description, price);

        Assert.True(result.IsFailure);
        Assert.Equal(expectedCode, result.Error.Code);
    }

    [Fact]
    public void Update_ChangesValuesButKeepsId()
    {
        var product = Product.Create("Keyboard", "Mechanical", 89.99m).Value;
        var originalId = product.Id;

        var result = product.Update("Keyboard Pro", null, 129m);

        Assert.True(result.IsSuccess);
        Assert.Equal(originalId, product.Id);
        Assert.Equal("Keyboard Pro", product.Name);
        Assert.Null(product.Description);
        Assert.Equal(129m, product.Price);
    }

    [Fact]
    public void Update_WithInvalidValues_FailsAndLeavesTheProductUnchanged()
    {
        var product = Product.Create("Keyboard", "Mechanical", 89.99m).Value;

        var result = product.Update("Keyboard", "Mechanical", -1m);

        Assert.Equal(ProductErrors.PriceNegative, result.Error);
        Assert.Equal(89.99m, product.Price);
    }
}
