using CleanApi.Application.Abstractions.Caching;
using CleanApi.Application.Abstractions.Messaging;
using CleanApi.Application.Abstractions.Persistence;
using CleanApi.Application.Common.Models;
using CleanApi.Application.Features.Products;
using CleanApi.Application.Features.Products.Commands.CreateProduct;
using CleanApi.Application.Features.Products.Commands.DeleteProduct;
using CleanApi.Application.Features.Products.Commands.UpdateProduct;
using CleanApi.Application.Features.Products.Queries.GetProducts;
using CleanApi.Domain.Common;
using Microsoft.Extensions.DependencyInjection;

namespace CleanApi.Application.UnitTests.Messaging;

/// <summary>Verifies the DI wiring: handler discovery and that resolved handlers run the validation pipeline.</summary>
public sealed class HandlerRegistrationTests
{
    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();
        services.AddScoped(_ => Substitute.For<IProductRepository>());
        services.AddScoped(_ => Substitute.For<IReadDbContext>());
        services.AddScoped(_ => Substitute.For<IUnitOfWork>());
        services.AddSingleton(_ => Substitute.For<ICacheService>());
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    [Fact]
    public void HandlerInterfaces_ResolveToThePipelineDecorators()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        Assert.IsType<CommandHandlerPipeline<CreateProductCommand, Guid>>(
            scope.ServiceProvider.GetRequiredService<ICommandHandler<CreateProductCommand, Guid>>());
        Assert.IsType<CommandHandlerPipeline<UpdateProductCommand>>(
            scope.ServiceProvider.GetRequiredService<ICommandHandler<UpdateProductCommand>>());
        Assert.IsType<CommandHandlerPipeline<DeleteProductCommand>>(
            scope.ServiceProvider.GetRequiredService<ICommandHandler<DeleteProductCommand>>());
        Assert.IsType<QueryHandlerPipeline<GetProductsQuery, PagedResult<ProductDto>>>(
            scope.ServiceProvider.GetRequiredService<IQueryHandler<GetProductsQuery, PagedResult<ProductDto>>>());
    }

    [Fact]
    public async Task Handle_DispatchesToHandler()
    {
        await using var provider = BuildProvider();
        await using var scope = provider.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<CreateProductCommand, Guid>>();

        var result = await handler.Handle(
            new CreateProductCommand("Keyboard", null, 10m), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.NotEqual(Guid.Empty, result.Value);
    }

    [Fact]
    public async Task Handle_WithInvalidRequest_ReturnsValidationErrorsWithoutRunningTheHandler()
    {
        await using var provider = BuildProvider();
        await using var scope = provider.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<CreateProductCommand, Guid>>();

        var result = await handler.Handle(new CreateProductCommand("", null, -1m), TestContext.Current.CancellationToken);

        var error = Assert.IsType<ValidationError>(result.Error);
        Assert.Contains("Name", error.Errors.Keys);
        Assert.Contains("Price", error.Errors.Keys);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>()
            .DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WithInvalidCommandWithoutValue_ReturnsAPlainFailedResult()
    {
        await using var provider = BuildProvider();
        await using var scope = provider.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<DeleteProductCommand>>();

        var result = await handler.Handle(new DeleteProductCommand(Guid.Empty), TestContext.Current.CancellationToken);

        var error = Assert.IsType<ValidationError>(result.Error);
        Assert.Contains("Id", error.Errors.Keys);
    }
}
