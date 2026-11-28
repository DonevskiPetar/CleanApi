using CleanApi.Domain.Products;
using FluentValidation;

namespace CleanApi.Application.Features.Products;

/// <summary>
/// Validation rules shared by the product commands. They mirror the invariants <see cref="Product"/> enforces itself,
/// so clients get every field error at once (the domain stops at the first one). The limits live in the domain.
/// </summary>
internal static class ProductRules
{
    public static IRuleBuilderOptions<T, string> ValidProductName<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(Product.NameMaxLength);

    public static IRuleBuilderOptions<T, string?> ValidProductDescription<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(Product.DescriptionMaxLength);

    public static IRuleBuilderOptions<T, decimal> ValidProductPrice<T>(this IRuleBuilder<T, decimal> rule) =>
        rule.GreaterThanOrEqualTo(0).PrecisionScale(Product.PricePrecision, Product.PriceScale, ignoreTrailingZeros: true);

    public static IRuleBuilderOptions<T, int?> ValidExpectedVersion<T>(this IRuleBuilder<T, int?> rule) =>
        rule.GreaterThan(0);
}
