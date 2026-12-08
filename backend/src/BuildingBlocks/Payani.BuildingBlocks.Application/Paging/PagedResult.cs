namespace Payani.BuildingBlocks.Application.Paging;

/// <summary>One page of items plus the total count, for list screens.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    public bool HasNextPage => Page < TotalPages;

    public bool HasPreviousPage => Page > 1;

    public static PagedResult<T> Empty(PageRequest request) => new([], request.Page, request.PageSize, 0);
}
