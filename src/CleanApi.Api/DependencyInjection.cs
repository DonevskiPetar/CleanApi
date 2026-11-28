using System.Net;
using System.Threading.RateLimiting;
using CleanApi.Api.ExceptionHandling;
using CleanApi.Api.OpenApi;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.AspNetCore.HttpOverrides;

namespace CleanApi.Api;

public static class DependencyInjection
{
    public static IServiceCollection AddPresentation(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddControllers();

        // ProductsController -> /api/products (also applies to generated links such as the Location header).
        services.AddRouting(options => options.LowercaseUrls = true);

        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
            context.ProblemDetails.Instance ??= $"{context.HttpContext.Request.Method} {context.HttpContext.Request.Path}");

        services.AddExceptionHandler<GlobalExceptionHandler>();

        var authenticationEnabled = configuration.GetValue<bool>("Authentication:Enabled");

        // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
        services.AddOpenApi(options =>
        {
            if (authenticationEnabled)
            {
                // Declares the bearer scheme, so Swagger UI shows "Authorize" and sends the token with every call.
                options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
            }
        });

        services.AddForwardedHeaders(configuration);
        services.AddSecurity(configuration);
        services.AddCorsPolicy(configuration);
        services.AddRateLimiting(configuration);

        services.AddRequestTimeouts(options => options.DefaultPolicy = new RequestTimeoutPolicy
        {
            Timeout = configuration.GetValue("RequestTimeout", TimeSpan.FromSeconds(30)),
            TimeoutStatusCode = StatusCodes.Status504GatewayTimeout,
        });

        return services;
    }

    /// <summary>
    /// JWT bearer authentication, secure by default: with <c>Authentication:Enabled</c> every endpoint requires an
    /// authenticated user unless it opts out with <c>AllowAnonymous</c> (health checks, OpenAPI document).
    /// Enabled everywhere except Development; the app refuses to start when it is enabled but not configured.
    /// </summary>
    private static void AddSecurity(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("Authentication");
        var authentication = services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme);

        if (!section.GetValue<bool>("Enabled"))
        {
            services.AddAuthorization();
            return;
        }

        var authority = section["Authority"];
        var audience = section["Audience"];
        if (string.IsNullOrWhiteSpace(authority) || string.IsNullOrWhiteSpace(audience))
        {
            throw new InvalidOperationException(
                "Authentication is enabled but 'Authentication:Authority' and 'Authentication:Audience' are not both set. " +
                "Configure your identity provider (e.g. Authentication__Authority / Authentication__Audience), " +
                "or set Authentication:Enabled to false.");
        }

        authentication.AddJwtBearer(options =>
        {
            options.Authority = authority;
            options.Audience = audience;
            options.MapInboundClaims = false;
        });

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    }

    /// <summary>Browsers may only call the API from the origins in <c>Cors:AllowedOrigins</c> (none by default).</summary>
    private static void AddCorsPolicy(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

        services.AddCors(options =>
        {
            if (origins.Length > 0)
            {
                options.AddDefaultPolicy(policy => policy
                    .WithOrigins(origins)
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .WithExposedHeaders("ETag", "Location"));
            }
        });
    }

    /// <summary>
    /// A fixed window per user (or per client IP when anonymous); over the limit returns 429.
    /// Behind a reverse proxy, enable forwarded headers so the client IP is the real one.
    /// </summary>
    private static void AddRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var permitLimit = configuration.GetValue("RateLimiting:PermitLimit", 100);
        var window = configuration.GetValue("RateLimiting:Window", TimeSpan.FromMinutes(1));

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    PartitionKey(context),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = permitLimit,
                        Window = window,
                        QueueLimit = 0,
                    }));
        });
    }

    /// <summary>
    /// The user's stable id (<c>sub</c>), else their name, else the client IP. Never a shared key: a token without
    /// a usable identity falls back to the IP instead of putting all such users in one bucket.
    /// </summary>
    private static string PartitionKey(HttpContext context)
    {
        var user = context.User.Identity?.IsAuthenticated == true
            ? context.User.FindFirst("sub")?.Value ?? context.User.Identity.Name
            : null;

        return string.IsNullOrWhiteSpace(user)
            ? $"ip:{context.Connection.RemoteIpAddress}"
            : $"user:{user}";
    }

    /// <summary>
    /// Behind a reverse proxy or load balancer, take the client IP and scheme from <c>X-Forwarded-For</c> /
    /// <c>X-Forwarded-Proto</c>, so rate limiting, logs and HTTPS redirection see the real client.
    /// Only proxies listed in <c>ForwardedHeaders:KnownProxies</c> / <c>KnownNetworks</c> (and localhost) are trusted:
    /// headers from anyone else are ignored, so clients cannot spoof their IP.
    /// </summary>
    private static void AddForwardedHeaders(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("ForwardedHeaders");
        if (!section.GetValue<bool>("Enabled"))
        {
            return;
        }

        var proxies = section.GetSection("KnownProxies").Get<string[]>() ?? [];
        var networks = section.GetSection("KnownNetworks").Get<string[]>() ?? [];

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

            foreach (var proxy in proxies)
            {
                options.KnownProxies.Add(IPAddress.Parse(proxy));
            }

            foreach (var network in networks)
            {
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
            }
        });
    }
}
