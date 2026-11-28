namespace CleanApi.Application.Features.Products;

/// <summary>Cache keys and tags for products, shared by the queries that fill and the commands that evict them.</summary>
internal static class ProductCacheKeys
{
    /// <summary>Tag on every cached product list page.</summary>
    public const string ListTag = "products:list";

    /// <summary>
    /// Only the first pages of the unfiltered list are cached: they are the hot ones, and capping the page
    /// bounds the number of list entries (pages × page sizes) a client can create.
    /// </summary>
    public const int MaxCachedPage = 10;

    /// <summary>Key, and tag, of a single product.</summary>
    public static string ById(Guid id) => $"products:{id:N}";

    public static string List(int page, int pageSize) => $"{ListTag}:{page}:{pageSize}";
}
