using CleanApi.Application.Abstractions.Caching;
using CleanApi.Application.Abstractions.Persistence;
using CleanApi.Infrastructure.Caching;
using CleanApi.Infrastructure.Persistence;
using CleanApi.Infrastructure.Persistence.Interceptors;
using CleanApi.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Caching.StackExchangeRedis;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace CleanApi.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Tag of the health checks that must pass before the instance receives traffic (<c>/health/ready</c>).</summary>
    public const string ReadinessTag = "ready";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(TimeProvider.System);

        services.AddPersistence(configuration);
        services.AddCaching(configuration);

        return services;
    }

    /// <summary>
    /// HybridCache with an in-memory L1 and, when <c>ConnectionStrings:Redis</c> is set, Redis as the shared L2.
    /// Without a Redis connection string the app still runs, with an in-memory cache per instance.
    /// </summary>
    private static void AddCaching(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(CachingOptions.SectionName);
        services.Configure<CachingOptions>(section);
        var options = section.Get<CachingOptions>() ?? new CachingOptions();

        var redisConnectionString = configuration.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redisConnectionString))
        {
            var redisOptions = ConfigurationOptions.Parse(redisConnectionString);

            // Never fail fast while Redis is unreachable: keep reconnecting in the background instead, so requests
            // fall back to L1 and the database straight away rather than each waiting for a connect timeout.
            // Forced here so a connection string without "abortConnect=false" cannot bring that problem back.
            redisOptions.AbortOnConnectFail = false;

            // While disconnected, fail each command at once instead of queueing it until it times out (5 s by default).
            // HybridCache treats a failed L2 call as a miss, so the request goes on to L1 / the database without waiting.
            redisOptions.BacklogPolicy = BacklogPolicy.FailFast;

            // One shared connection, opened while the app boots so the first request does not pay for it.
            services.AddSingleton(new RedisConnection(redisOptions));
            services.AddHostedService<RedisConnectionWarmup>();

            // HybridCache picks up the registered IDistributedCache as its L2.
            services.AddStackExchangeRedisCache(redis => redis.InstanceName = options.KeyPrefix);
            services.AddOptions<RedisCacheOptions>()
                .Configure<RedisConnection>((redis, connection) => redis.ConnectionMultiplexerFactory = connection.GetAsync);

            services.AddHealthChecks().AddCheck<DistributedCacheHealthCheck>("redis", tags: [ReadinessTag]);
        }

        services.AddHybridCache(hybrid => hybrid.DefaultEntryOptions = new HybridCacheEntryOptions
        {
            Expiration = options.DefaultExpiration,
            LocalCacheExpiration = options.LocalExpiration,
        });

        services.AddSingleton<ICacheService, HybridCacheService>();
    }

    private static void AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Database");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Connection string 'Database' is not configured. Set it in appsettings.Development.json for local runs, " +
                "or with the ConnectionStrings__Database environment variable for other environments.");
        }

        services.AddScoped<AuditableEntityInterceptor>();

        services.AddDbContext<AppDbContext>((serviceProvider, options) => options
            .UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure())
            .AddInterceptors(serviceProvider.GetRequiredService<AuditableEntityInterceptor>()));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AppDbContext>());

        // Write side: one repository per aggregate root.
        services.AddScoped<IProductRepository, ProductRepository>();

        // Read side: the same context, exposed to query handlers as no-tracking queryables only.
        services.AddScoped<IReadDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database", tags: [ReadinessTag]);
    }

    /// <summary>
    /// Applies pending EF Core migrations. Meant for Development and Test. EF Core takes a database lock while
    /// migrating, so several instances starting at once do not apply the same migration twice.
    /// </summary>
    public static async Task ApplyMigrationsAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.MigrateAsync();
    }
}
