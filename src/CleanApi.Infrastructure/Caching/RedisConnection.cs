using Microsoft.Extensions.Hosting;
using StackExchange.Redis;

namespace CleanApi.Infrastructure.Caching;

/// <summary>
/// The one Redis connection of the app, shared with the Redis cache. Connecting is started while the app boots
/// (see <see cref="RedisConnectionWarmup"/>) instead of on the first cache call, so no request waits for it.
/// </summary>
internal sealed class RedisConnection(ConfigurationOptions options) : IAsyncDisposable
{
    private readonly Lazy<Task<IConnectionMultiplexer>> _connection =
        new(async () => await ConnectionMultiplexer.ConnectAsync(options));

    public Task<IConnectionMultiplexer> GetAsync() => _connection.Value;

    public async ValueTask DisposeAsync()
    {
        if (_connection.IsValueCreated)
        {
            await (await _connection.Value).DisposeAsync();
        }
    }
}

/// <summary>
/// Connects to Redis before the app starts accepting requests. With <c>AbortOnConnectFail</c> off this never fails:
/// when Redis is down it gives up after <c>connectTimeout</c> and the connection keeps retrying in the background.
/// </summary>
internal sealed class RedisConnectionWarmup(RedisConnection connection) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => connection.GetAsync().WaitAsync(cancellationToken);

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
