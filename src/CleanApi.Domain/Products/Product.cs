using CleanApi.Domain.Common;

namespace CleanApi.Domain.Products;

/// <summary>
/// Sample aggregate. Replace or extend it with your own entities.
/// State changes go through methods that enforce the invariants, so an invalid product cannot exist,
/// whichever code path creates or changes it.
/// </summary>
public sealed class Product : Entity
{
    public const int NameMaxLength = 200;
    public const int DescriptionMaxLength = 2000;
    public const int PricePrecision = 18;
    public const int PriceScale = 2;

    // 10^(precision - scale): the smallest price that no longer fits in decimal(18,2).
    private const decimal PriceUpperBound = 10_000_000_000_000_000m;

    // Required by EF Core.
    private Product()
    {
    }

    private Product(string name, string? description, decimal price)
    {
        Name = name;
        Description = description;
        Price = price;
    }

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public decimal Price { get; private set; }

    public static Result<Product> Create(string name, string? description, decimal price)
    {
        if (Validate(name, description, price) is { } error)
        {
            return error;
        }

        return new Product(name, description, price);
    }

    public Result Update(string name, string? description, decimal price)
    {
        if (Validate(name, description, price) is { } error)
        {
            return error;
        }

        Name = name;
        Description = description;
        Price = price;

        return Result.Success();
    }

    private static Error? Validate(string name, string? description, decimal price)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return ProductErrors.NameRequired;
        }

        if (name.Length > NameMaxLength)
        {
            return ProductErrors.NameTooLong;
        }

        if (description?.Length > DescriptionMaxLength)
        {
            return ProductErrors.DescriptionTooLong;
        }

        if (price < 0)
        {
            return ProductErrors.PriceNegative;
        }

        if (price >= PriceUpperBound || decimal.Round(price, PriceScale) != price)
        {
            return ProductErrors.PriceOutOfRange;
        }

        return null;
    }
}
