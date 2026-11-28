using CleanApi.Application.Abstractions.Caching;
using CleanApi.Application.Abstractions.Messaging;
using CleanApi.Application.Abstractions.Persistence;
using CleanApi.Application.Common.Behaviors;
using CleanApi.Application.Common.Models;
using CleanApi.Application.Features.Products;
using CleanApi.Application.Features.Products.Commands.CreateProduct;
using CleanApi.Application.Features.Products.Commands.DeleteProduct;
using CleanApi.Application.Features.Products.Commands.UpdateProduct;
using CleanApi.Application.Features.Products.Queries.GetProductById;
using CleanApi.Application.Features.Products.Queries.GetProducts;
using CleanApi.Domain.Common;
using CleanApi.Domain.Products;
using Microsoft.Extensions.DependencyInjection;

namespace CleanApi.Application.UnitTests.Caching;

public sealed class CachingBehaviorTests
{
    private readonly ICacheService _cache = Substitute.For<ICacheService>();

    [Fact]
    public void AddApplication_CachedQuery_RunsCachingInnermost_AfterValidation()
    {
        using var provider = BuildProvider();

        var behaviors = provider.GetServices<IPipelineBehavior<GetProductByIdQuery, Result<ProductDto>>>()
            .Select(b => b.GetType().GetGenericTypeDefinition())
            .ToList();

        Assert.Equal(
            [typeof(LoggingBehavior<,>), typeof(ValidationBehavior<,>), typeof(CacheInvalidationBehavior<,>), typeof(CachingBehavior<,>)],
            behaviors);
    }

    [Fact]
    public void AddApplication_Command_IsNotCached()
    {
        using var provider = BuildProvider();

        var behaviors = provider.GetServices<IPipelineBehavior<CreateProductCommand, Result<Guid>>>();

        Assert.DoesNotContain(behaviors, b => b.GetType().GetGenericTypeDefinition() == typeof(CachingBehavior<,>));
    }

    [Fact]
    public async Task CachingBehavior_UsesTheQueryKeyAndTags()
    {
        var id = Guid.NewGuid();
        var behavior = new CachingBehavior<GetProductByIdQuery, ProductDto>(_cache);

        await behavior.Handle(new GetProductByIdQuery(id), _ => throw new InvalidOperationException(), Ct);

        await _cache.Received(1).GetOrCreateAsync(
            ProductCacheKeys.ById(id),
            Arg.Any<Func<CancellationToken, Task<Result<ProductDto>>>>(),
            Arg.Is<IReadOnlyCollection<string>>(t => t.SequenceEqual(new[] { ProductCacheKeys.ById(id) })),
            null,
            Ct);
    }

    [Fact]
    public async Task CachingBehavior_PassesTheCacheTokenToTheRestOfThePipeline()
    {
        using var cacheToken = new CancellationTokenSource();
        _cache.GetOrCreateAsync(
                Arg.Any<string>(),
                Arg.Any<Func<CancellationToken, Task<Result<ProductDto>>>>(),
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Func<CancellationToken, Task<Result<ProductDto>>>>()(cacheToken.Token));
        CancellationToken seenByHandler = default;
        var behavior = new CachingBehavior<GetProductByIdQuery, ProductDto>(_cache);

        await behavior.Handle(
            new GetProductByIdQuery(Guid.NewGuid()),
            ct =>
            {
                seenByHandler = ct;
                return Task.FromResult<Result<ProductDto>>(ProductErrors.NotFound(Guid.Empty));
            },
            Ct);

        Assert.Equal(cacheToken.Token, seenByHandler);
    }

    [Fact]
    public async Task CachingBehavior_NotCacheableRequest_SkipsTheCache()
    {
        var behavior = new CachingBehavior<GetProductsQuery, PagedResult<ProductDto>>(_cache);
        var page = new PagedResult<ProductDto>([], 1, 20, 0);

        var result = await behavior.Handle(
            new GetProductsQuery(1, 20, "keyboard"), _ => Task.FromResult<Result<PagedResult<ProductDto>>>(page), Ct);

        Assert.Same(page, result.Value);
        await _cache.DidNotReceiveWithAnyArgs()
            .GetOrCreateAsync<PagedResult<ProductDto>>(default!, default!, default!, default, Ct);
    }

    [Theory]
    [InlineData(1, 20, null, true)]
    [InlineData(ProductCacheKeys.MaxCachedPage, 100, "  ", true)]
    [InlineData(ProductCacheKeys.MaxCachedPage + 1, 20, null, false)]
    [InlineData(1, 20, "kb", false)]
    public void ProductList_IsCachedOnlyForTheFirstUnfilteredPages(int page, int pageSize, string? search, bool expected)
    {
        ICachedQuery query = new GetProductsQuery(page, pageSize, search);

        Assert.Equal(expected, query.IsCacheable);
    }

    [Fact]
    public void ProductListKeys_DifferPerPageAndSize_AndShareTheListTag()
    {
        ICachedQuery a = new GetProductsQuery(1, 20);
        ICachedQuery b = new GetProductsQuery(2, 20);
        ICachedQuery c = new GetProductsQuery(1, 50);

        Assert.Equal(3, new[] { a.CacheKey, b.CacheKey, c.CacheKey }.Distinct().Count());
        Assert.All([a, b, c], q => Assert.Equal([ProductCacheKeys.ListTag], q.CacheTags));
    }

    [Fact]
    public async Task CacheInvalidation_OnSuccess_EvictsTheCommandTags()
    {
        var id = Guid.NewGuid();
        var behavior = new CacheInvalidationBehavior<DeleteProductCommand, Result>(_cache);

        await behavior.Handle(new DeleteProductCommand(id), _ => Task.FromResult(Result.Success()), Ct);

        await _cache.Received(1).RemoveByTagsAsync(
            Arg.Is<IEnumerable<string>>(t => t.SequenceEqual(new[] { ProductCacheKeys.ById(id), ProductCacheKeys.ListTag })),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CacheInvalidation_OnFailure_LeavesTheCacheAlone()
    {
        var id = Guid.NewGuid();
        var behavior = new CacheInvalidationBehavior<UpdateProductCommand, Result>(_cache);

        await behavior.Handle(
            new UpdateProductCommand(id, "Name", null, 1m),
            _ => Task.FromResult(Result.Failure(ProductErrors.NotFound(id))),
            Ct);

        await _cache.DidNotReceiveWithAnyArgs().RemoveByTagsAsync(default!, Ct);
    }

    [Fact]
    public async Task CacheInvalidation_RequestWithoutTags_IsPassedThrough()
    {
        var behavior = new CacheInvalidationBehavior<GetProductByIdQuery, Result<ProductDto>>(_cache);

        await behavior.Handle(
            new GetProductByIdQuery(Guid.NewGuid()),
            _ => Task.FromResult<Result<ProductDto>>(ProductErrors.NotFound(Guid.Empty)),
            Ct);

        await _cache.DidNotReceiveWithAnyArgs().RemoveByTagsAsync(default!, Ct);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ServiceProvider BuildProvider() => new ServiceCollection()
        .AddLogging()
        .AddApplication()
        .AddSingleton<ICacheService>(_cache)
        .AddSingleton<IProductRepository>(Substitute.For<IProductRepository>())
        .AddSingleton<IReadDbContext>(Substitute.For<IReadDbContext>())
        .AddSingleton<IUnitOfWork>(Substitute.For<IUnitOfWork>())
        .BuildServiceProvider();
}
