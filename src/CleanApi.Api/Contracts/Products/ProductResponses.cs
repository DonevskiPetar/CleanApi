using CleanApi.Application.Features.Products;

namespace CleanApi.Api.Contracts.Products;

// HTTP response bodies. Mapped from the Application read models, so renaming or reshaping a DTO
// never changes the public contract by accident.

/// <param name="Version">Concurrency token; also sent as the <c>ETag</c> header. Send it back as <c>If-Match</c>.</param>
public sealed record ProductResponse(
    Guid Id,
    string Name,
    string? Description,
    decimal Price,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    int Version);

/// <summary>Body of <c>201 Created</c>; the <c>Location</c> header points at the new product.</summary>
public sealed record ProductCreatedResponse(Guid Id);

internal static class ProductResponseMappings
{
    public static ProductResponse ToResponse(this ProductDto product) => new(
        product.Id,
        product.Name,
        product.Description,
        product.Price,
        product.CreatedAtUtc,
        product.UpdatedAtUtc,
        product.Version);
}
