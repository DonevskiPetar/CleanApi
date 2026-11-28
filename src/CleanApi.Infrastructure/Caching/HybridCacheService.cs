using CleanApi.Application.Abstractions.Caching;
using CleanApi.Domain.Common;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CleanApi.Infrastructure.Caching;

/// <summary>
/// <see cref="ICacheService"/> on top of <see cref="HybridCache"/>: an in-memory L1 per instance and,
/// when <c>ConnectionStrings:Redis</c> is set, Redis as the shared L2. Values are serialized with System.Text.Json.
/// </summary>
internal sealed partial class HybridCacheService(
    HybridCache cache,
    IOptions<CachingOptions> options,
    ILogger<HybridCacheService> logger) : ICacheService
{
    private readonly CachingOptions _options = options.Value;

    public async Task<Result<T>> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, Task<Result<T>>> factory,
        IReadOnlyCollection<string> tags,
        TimeSpan? expiration = null,
        CancellationToken cancellationToken = default)
    {
        var entryOptions = new HybridCacheEntryOptions
        {
            Expiration = expiration ?? _options.DefaultExpiration,
            LocalCacheExpiration = Min(expiration ?? _options.DefaultExpiration, _options.LocalExpiration),
        };

        var call = new FactoryCall<T>(factory);

        try
        {
            return await cache.GetOrCreateAsync(
                key,
                call,
                static async (call, ct) =>
                {
                    call.Ran = true;
                    var result = await call.Factory(ct);

                    // HybridCache stores whatever the factory returns. Throwing is the only way to skip storing,
                    // and the exception reaches every caller waiting on this key, each of which gets the failure back.
                    return result.IsSuccess ? result.Value : throw new UncacheableResultException(result);
                },
                entryOptions,
                tags,
                cancellationToken);
        }
        catch (UncacheableResultException ex)
        {
            return (Result<T>)ex.Result;
        }
        catch (Exception) when (!call.Ran && !cancellationToken.IsCancellationRequested)
        {
            // This caller joined a fill that another request started, and that fill failed. It ran with the other
            // request's services (its DbContext), which may have been disposed because that request was cancelled.
            // That is not this caller's failure, so run its own factory, with its own services, once.
            return await factory(cancellationToken);
        }
    }

    public async Task RemoveByTagsAsync(IEnumerable<string> tags, CancellationToken cancellationToken = default)
    {
        try
        {
            await cache.RemoveByTagAsync(tags, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The write that triggered this is already committed; failing the request now would only mislead the caller.
            // Stale entries still expire on their own (Caching:DefaultExpiration).
            LogInvalidationFailed(logger, ex);
        }
    }

    private static TimeSpan Min(TimeSpan a, TimeSpan b) => a < b ? a : b;

    [LoggerMessage(Level = LogLevel.Error, Message = "Cache tag invalidation failed; entries stay stale until they expire")]
    private static partial void LogInvalidationFailed(ILogger logger, Exception exception);

    /// <summary>
    /// The factory state of one caller. HybridCache runs only the first caller's factory for a key, so
    /// <see cref="Ran"/> tells each caller whether the fill it awaited was its own.
    /// </summary>
    private sealed class FactoryCall<T>(Func<CancellationToken, Task<Result<T>>> factory)
    {
        public Func<CancellationToken, Task<Result<T>>> Factory { get; } = factory;

        public bool Ran { get; set; }
    }

    /// <summary>Carries a failed result out of the HybridCache factory so it is returned without being cached.</summary>
    private sealed class UncacheableResultException(Result result) : Exception("The result is a failure and is not cached.")
    {
        public Result Result { get; } = result;
    }
}
