namespace CleanApi.Application.Features.Products;

/// <summary>
/// Read model returned by the product queries. <see cref="Version"/> is the optimistic concurrency token:
/// send it back (as the HTTP <c>If-Match</c> header) to update or delete only the version you have seen.
/// </summary>
public sealed record ProductDto(
    Guid Id,
    string Name,
    string? Description,
    decimal Price,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    int Version);
