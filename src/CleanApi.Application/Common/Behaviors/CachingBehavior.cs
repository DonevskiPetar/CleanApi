using CleanApi.Application.Abstractions.Caching;
using CleanApi.Application.Abstractions.Messaging;
using CleanApi.Domain.Common;

namespace CleanApi.Application.Common.Behaviors;

/// <summary>
/// Serves <see cref="ICachedQuery{TResponse}"/> responses from the cache. Registered per cached query type
/// (see <c>DependencyInjection.AddCachingBehaviors</c>) after validation, so invalid requests never reach the cache.
/// </summary>
internal sealed class CachingBehavior<TQuery, TValue>(ICacheService cache)
    : IPipelineBehavior<TQuery, Result<TValue>>
    where TQuery : ICachedQuery<TValue>
{
    public Task<Result<TValue>> Handle(
        TQuery request, RequestHandlerDelegate<Result<TValue>> next, CancellationToken cancellationToken)
    {
        if (!request.IsCacheable)
        {
            return next(cancellationToken);
        }

        // The cache hands its own token to the factory: one fill is shared by every caller waiting on the key,
        // and it is only cancelled once all of them have given up.
        return cache.GetOrCreateAsync(
            request.CacheKey,
            ct => next(ct),
            request.CacheTags,
            request.CacheExpiration,
            cancellationToken);
    }
}
