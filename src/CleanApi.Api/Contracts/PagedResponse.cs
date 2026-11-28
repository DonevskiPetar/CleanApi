using CleanApi.Application.Common.Models;

namespace CleanApi.Api.Contracts;

/// <summary>A page of items with its paging metadata.</summary>
public sealed record PagedResponse<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages,
    bool HasPreviousPage,
    bool HasNextPage);

internal static class PagedResponseMappings
{
    public static PagedResponse<TResponse> ToResponse<TItem, TResponse>(
        this PagedResult<TItem> page, Func<TItem, TResponse> map) => new(
        page.Items.Select(map).ToList(),
        page.Page,
        page.PageSize,
        page.TotalCount,
        page.TotalPages,
        page.HasPreviousPage,
        page.HasNextPage);
}
