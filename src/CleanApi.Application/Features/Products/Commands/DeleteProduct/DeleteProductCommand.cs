using CleanApi.Application.Abstractions.Caching;
using CleanApi.Application.Abstractions.Messaging;

namespace CleanApi.Application.Features.Products.Commands.DeleteProduct;

/// <param name="ExpectedVersion">When set, the product is only deleted if it is still at this version.</param>
public sealed record DeleteProductCommand(Guid Id, int? ExpectedVersion = null) : ICommand, ICacheInvalidatingCommand
{
    IReadOnlyCollection<string> ICacheInvalidatingCommand.CacheTagsToInvalidate =>
        [ProductCacheKeys.ById(Id), ProductCacheKeys.ListTag];
}
