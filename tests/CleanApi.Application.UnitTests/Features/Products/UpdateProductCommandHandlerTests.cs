using CleanApi.Application.Abstractions.Persistence;
using CleanApi.Application.Features.Products.Commands.UpdateProduct;
using CleanApi.Domain.Common;
using CleanApi.Domain.Products;

namespace CleanApi.Application.UnitTests.Features.Products;

public sealed class UpdateProductCommandHandlerTests
{
    private readonly IProductRepository _productRepository = Substitute.For<IProductRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly UpdateProductCommandHandler _handler;
    private readonly Product _product = Product.Create("Keyboard", null, 10m).Value;

    public UpdateProductCommandHandlerTests()
    {
        _handler = new UpdateProductCommandHandler(_productRepository, _unitOfWork);
        _productRepository.GetByIdAsync(_product.Id, Arg.Any<CancellationToken>()).Returns(_product);
    }

    [Fact]
    public async Task Handle_WhenProductExists_UpdatesAndSaves()
    {
        var result = await Handle(new UpdateProductCommand(_product.Id, "Keyboard Pro", "RGB", 20m));

        Assert.True(result.IsSuccess);
        Assert.Equal("Keyboard Pro", _product.Name);
        Assert.Equal(20m, _product.Price);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenProductDoesNotExist_ReturnsNotFound()
    {
        var id = Guid.NewGuid();

        var result = await Handle(new UpdateProductCommand(id, "Keyboard", null, 10m));

        Assert.Equal(ProductErrors.NotFound(id), result.Error);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenNewNameBelongsToAnotherProduct_ReturnsConflict()
    {
        _productRepository.NameExistsAsync("Mouse", _product.Id, Arg.Any<CancellationToken>()).Returns(true);

        var result = await Handle(new UpdateProductCommand(_product.Id, "Mouse", null, 10m));

        Assert.Equal(ErrorType.Conflict, result.Error.Type);
        Assert.Equal("Keyboard", _product.Name); // unchanged
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenExpectedVersionIsOutdated_ReturnsConcurrencyConflictWithoutChanging()
    {
        // A new product is at version 0 until it is saved; the caller claims to have seen version 3.
        var result = await Handle(new UpdateProductCommand(_product.Id, "Keyboard Pro", null, 20m, ExpectedVersion: 3));

        Assert.Equal(ProductErrors.ConcurrencyConflict(_product.Id), result.Error);
        Assert.Equal("Keyboard", _product.Name);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenSomeoneElseSavedInBetween_ReturnsConcurrencyConflict()
    {
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns<int>(_ => throw new ConcurrencyConflictException());

        var result = await Handle(new UpdateProductCommand(_product.Id, "Keyboard Pro", null, 20m));

        Assert.Equal(ProductErrors.ConcurrencyConflict(_product.Id), result.Error);
    }

    [Fact]
    public async Task Handle_WhenAConcurrentRequestTookTheName_ReturnsConflict()
    {
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns<int>(_ => throw new UniqueConstraintViolationException());

        var result = await Handle(new UpdateProductCommand(_product.Id, "Mouse", null, 20m));

        Assert.Equal(ProductErrors.NameNotUnique("Mouse"), result.Error);
    }

    private Task<Result> Handle(UpdateProductCommand command) =>
        _handler.Handle(command, TestContext.Current.CancellationToken);
}
