using CleanApi.Domain.Products;
using FluentValidation;

namespace CleanApi.Application.Features.Products.Queries.GetProducts;

internal sealed class GetProductsQueryValidator : AbstractValidator<GetProductsQuery>
{
    public GetProductsQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(Product.NameMaxLength);
    }
}
