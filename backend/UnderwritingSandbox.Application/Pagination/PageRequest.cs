namespace UnderwritingSandbox.Application.Pagination;

public sealed record PageRequest(int Page, int PageSize)
{
    public long Offset => (Page - 1L) * PageSize;
}

public sealed record PageResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
