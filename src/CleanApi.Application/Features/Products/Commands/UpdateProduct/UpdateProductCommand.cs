using CleanApi.Application.Abstractions.Caching;
using CleanApi.Application.Abstractions.Messaging;

namespace CleanApi.Application.Features.Products.Commands.UpdateProduct;

/// <param name="ExpectedVersion">
/// The <c>Version</c> the caller last read. When set, the update only succeeds if the product is still at that
/// version (otherwise a conflict). <see langword="null"/> skips that check; concurrent saves are still detected.
/// </param>
public sealed record UpdateProductCommand(
    Guid Id, string Name, string? Description, decimal Price, int? ExpectedVersion = null)
    : ICommand, ICacheInvalidatingCommand
{
    IReadOnlyCollection<string> ICacheInvalidatingCommand.CacheTagsToInvalidate =>
        [ProductCacheKeys.ById(Id), ProductCacheKeys.ListTag];
}
