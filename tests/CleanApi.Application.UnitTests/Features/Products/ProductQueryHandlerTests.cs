using CleanApi.Application.Abstractions.Persistence;
using CleanApi.Application.Features.Products.Queries.GetProductById;
using CleanApi.Application.Features.Products.Queries.GetProducts;
using CleanApi.Domain.Common;
using CleanApi.Domain.Products;
using Microsoft.EntityFrameworkCore;

namespace CleanApi.Application.UnitTests.Features.Products;

/// <summary>Query handlers run their LINQ against EF Core's in-memory provider.</summary>
public sealed class ProductQueryHandlerTests : IDisposable
{
    private readonly TestReadDbContext _db = new(
        new DbContextOptionsBuilder<TestReadDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public async Task GetProductById_WhenFound_ReturnsTheReadModel()
    {
        var product = Seed("Keyboard", "Mechanical", 89.99m);
        var handler = new GetProductByIdQueryHandler(_db);

        var result = await handler.Handle(new GetProductByIdQuery(product.Id), TestContext.Current.CancellationToken);

        Assert.Equal(product.Id, result.Value.Id);
        Assert.Equal("Keyboard", result.Value.Name);
        Assert.Equal("Mechanical", result.Value.Description);
        Assert.Equal(89.99m, result.Value.Price);
    }

    [Fact]
    public async Task GetProductById_WhenMissing_ReturnsNotFound()
    {
        var handler = new GetProductByIdQueryHandler(_db);

        var result = await handler.Handle(new GetProductByIdQuery(Guid.NewGuid()), TestContext.Current.CancellationToken);

        Assert.Equal(ErrorType.NotFound, result.Error.Type);
    }

    [Fact]
    public async Task GetProducts_ReturnsThePageOrderedByName_WithPagingMetadata()
    {
        foreach (var name in new[] { "E", "C", "A", "D", "B" })
        {
            Seed(name, null, 1m);
        }

        var handler = new GetProductsQueryHandler(_db);

        var result = await handler.Handle(new GetProductsQuery(2, 2), TestContext.Current.CancellationToken);

        Assert.Equal(["C", "D"], result.Value.Items.Select(p => p.Name));
        Assert.Equal(5, result.Value.TotalCount);
        Assert.Equal(3, result.Value.TotalPages);
        Assert.True(result.Value.HasPreviousPage);
        Assert.True(result.Value.HasNextPage);
    }

    [Theory]
    [InlineData("  board  ", 1)]
    [InlineData("   ", 2)]
    [InlineData(null, 2)]
    public async Task GetProducts_FiltersByTheTrimmedSearch(string? search, int expectedCount)
    {
        Seed("Keyboard", null, 1m);
        Seed("Mouse", null, 1m);
        var handler = new GetProductsQueryHandler(_db);

        var result = await handler.Handle(new GetProductsQuery(1, 20, search), TestContext.Current.CancellationToken);

        Assert.Equal(expectedCount, result.Value.TotalCount);
    }

    public void Dispose() => _db.Dispose();

    private Product Seed(string name, string? description, decimal price)
    {
        var product = Product.Create(name, description, price).Value;
        _db.Set<Product>().Add(product);
        _db.SaveChanges();
        return product;
    }

    private sealed class TestReadDbContext(DbContextOptions<TestReadDbContext> options) : DbContext(options), IReadDbContext
    {
        IQueryable<Product> IReadDbContext.Products => Set<Product>().AsNoTracking();

        protected override void OnModelCreating(ModelBuilder modelBuilder) =>
            modelBuilder.Entity<Product>().HasKey(p => p.Id);
    }
}
