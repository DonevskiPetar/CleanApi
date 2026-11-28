using CleanApi.Application.Abstractions.Caching;
using CleanApi.Application.Abstractions.Messaging;

namespace CleanApi.Application.Features.Products.Commands.CreateProduct;

/// <summary>Creates a product and returns its id; read it back with <c>GetProductByIdQuery</c>.</summary>
public sealed record CreateProductCommand(string Name, string? Description, decimal Price)
    : ICommand<Guid>, ICacheInvalidatingCommand
{
    IReadOnlyCollection<string> ICacheInvalidatingCommand.CacheTagsToInvalidate => [ProductCacheKeys.ListTag];
}
