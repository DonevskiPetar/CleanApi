using CleanApi.Application.Abstractions.Persistence;
using CleanApi.Application.Features.Products.Commands.CreateProduct;
using CleanApi.Domain.Common;
using CleanApi.Domain.Products;

namespace CleanApi.Application.UnitTests.Features.Products;

public sealed class CreateProductCommandHandlerTests
{
    private readonly IProductRepository _productRepository = Substitute.For<IProductRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly CreateProductCommandHandler _handler;

    public CreateProductCommandHandlerTests()
    {
        _handler = new CreateProductCommandHandler(_productRepository, _unitOfWork);
    }

    [Fact]
    public async Task Handle_WhenNameIsUnique_AddsProductSavesAndReturnsItsId()
    {
        Product? added = null;
        _productRepository.Add(Arg.Do<Product>(p => added = p));

        var result = await _handler.Handle(
            new CreateProductCommand("Keyboard", "Mechanical", 89.99m), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.NotNull(added);
        Assert.Equal(added.Id, result.Value);
        Assert.Equal("Keyboard", added.Name);
        Assert.Equal(89.99m, added.Price);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenNameAlreadyExists_ReturnsConflictAndDoesNotSave()
    {
        _productRepository
            .NameExistsAsync("Keyboard", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await _handler.Handle(
            new CreateProductCommand("Keyboard", null, 10m), TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Conflict, result.Error.Type);
        _productRepository.DidNotReceive().Add(Arg.Any<Product>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenAConcurrentRequestCreatedTheSameName_ReturnsConflict()
    {
        // The pre-check passed, but another request inserted the name before this save: the unique index rejects it.
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns<int>(_ => throw new UniqueConstraintViolationException());

        var result = await _handler.Handle(
            new CreateProductCommand("Keyboard", null, 10m), TestContext.Current.CancellationToken);

        Assert.Equal(ProductErrors.NameNotUnique("Keyboard"), result.Error);
    }

    [Fact]
    public async Task Handle_WhenTheDomainRejectsTheValues_ReturnsTheDomainErrorAndDoesNotSave()
    {
        var result = await _handler.Handle(
            new CreateProductCommand("Keyboard", null, -5m), TestContext.Current.CancellationToken);

        Assert.Equal(ProductErrors.PriceNegative, result.Error);
        _productRepository.DidNotReceive().Add(Arg.Any<Product>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
