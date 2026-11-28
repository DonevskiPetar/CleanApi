using CleanApi.Domain.Common;

namespace CleanApi.Domain.Products;

public static class ProductErrors
{
    public static readonly Error NameRequired =
        Error.Validation("Products.NameRequired", "A product name is required.");

    public static readonly Error NameTooLong =
        Error.Validation("Products.NameTooLong", $"A product name can have at most {Product.NameMaxLength} characters.");

    public static readonly Error DescriptionTooLong = Error.Validation(
        "Products.DescriptionTooLong", $"A product description can have at most {Product.DescriptionMaxLength} characters.");

    public static readonly Error PriceNegative =
        Error.Validation("Products.PriceNegative", "A price cannot be negative.");

    public static readonly Error PriceOutOfRange = Error.Validation(
        "Products.PriceOutOfRange",
        $"A price can have at most {Product.PriceScale} decimals and {Product.PricePrecision - Product.PriceScale} integer digits.");

    public static Error NotFound(Guid id) =>
        Error.NotFound("Products.NotFound", $"Product with id '{id}' was not found.");

    public static Error NameNotUnique(string name) =>
        Error.Conflict("Products.NameNotUnique", $"A product named '{name}' already exists.");

    public static Error ConcurrencyConflict(Guid id) => Error.Conflict(
        "Products.ConcurrencyConflict",
        $"Product '{id}' was changed by someone else. Reload it and apply your change again.");
}
