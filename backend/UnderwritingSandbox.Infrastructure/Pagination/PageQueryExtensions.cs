using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Application.Pagination;

namespace UnderwritingSandbox.Infrastructure.Pagination;

internal static class PageQueryExtensions
{
    public static async Task<PageResult<T>> ReadPageAsync<T>(this IQueryable<T> query, PageRequest page,
        CancellationToken cancellationToken)
    {
        var totalCount = await query.CountAsync(cancellationToken);
        var items = page.Offset < totalCount
            ? await query.Skip((int)page.Offset).Take(page.PageSize).ToListAsync(cancellationToken)
            : [];

        return new PageResult<T>(items, page.Page, page.PageSize, totalCount);
    }
}
