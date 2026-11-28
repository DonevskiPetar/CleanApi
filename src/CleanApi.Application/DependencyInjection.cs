using System.Reflection;
using CleanApi.Application.Abstractions.Caching;
using CleanApi.Application.Abstractions.Messaging;
using CleanApi.Application.Common.Behaviors;
using CleanApi.Domain.Common;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CleanApi.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddRequestHandlers(assembly);

        // Pipeline behaviors, outermost first.
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(CacheInvalidationBehavior<,>));
        services.AddCachingBehaviors(assembly);

        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        return services;
    }

    /// <summary>
    /// Registers <see cref="CachingBehavior{TQuery,TValue}"/> for every <see cref="ICachedQuery{TResponse}"/> in the assembly.
    /// Registered per closed type because the behavior needs the query's value type to cache it.
    /// </summary>
    private static void AddCachingBehaviors(this IServiceCollection services, Assembly assembly)
    {
        var cachedQueries = assembly.GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false, IsGenericTypeDefinition: false })
            .SelectMany(t => t.GetInterfaces()
                .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(ICachedQuery<>))
                .Select(i => (Query: t, Value: i.GetGenericArguments()[0])));

        foreach (var (query, value) in cachedQueries)
        {
            services.AddScoped(
                typeof(IPipelineBehavior<,>).MakeGenericType(query, typeof(Result<>).MakeGenericType(value)),
                typeof(CachingBehavior<,>).MakeGenericType(query, value));
        }
    }

    /// <summary>Handler interface → the decorator that runs it through the pipeline behaviors.</summary>
    private static readonly Dictionary<Type, Type> HandlerPipelines = new()
    {
        [typeof(ICommandHandler<>)] = typeof(CommandHandlerPipeline<>),
        [typeof(ICommandHandler<,>)] = typeof(CommandHandlerPipeline<,>),
        [typeof(IQueryHandler<,>)] = typeof(QueryHandlerPipeline<,>),
    };

    /// <summary>
    /// Registers every concrete command and query handler in the assembly. The handler interface
    /// (e.g. <c>ICommandHandler&lt;CreateProductCommand, ProductResponse&gt;</c>) resolves to a decorator that wraps
    /// the handler in the pipeline behaviors, so injecting the interface is all a caller needs.
    /// </summary>
    private static void AddRequestHandlers(this IServiceCollection services, Assembly assembly)
    {
        var registrations = assembly.GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false, IsGenericTypeDefinition: false })
            .SelectMany(t => t.GetInterfaces()
                .Where(i => i.IsGenericType && HandlerPipelines.ContainsKey(i.GetGenericTypeDefinition()))
                .Select(i => (Service: i, Implementation: t)));

        foreach (var (service, implementation) in registrations)
        {
            var pipeline = HandlerPipelines[service.GetGenericTypeDefinition()]
                .MakeGenericType(service.GetGenericArguments());

            services.TryAddScoped(implementation);
            services.AddScoped(service, sp =>
                ActivatorUtilities.CreateInstance(sp, pipeline, sp.GetRequiredService(implementation)));
        }
    }
}
