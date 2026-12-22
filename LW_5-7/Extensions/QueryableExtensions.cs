using LW_5_7.Dtos;
using Microsoft.EntityFrameworkCore;

namespace LW_5_7.Extensions;

public static class QueryableExtensions
{
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query, PageQuery page, CancellationToken ct)
    {
        int TotalCount = await query.CountAsync(ct);

        var items = await query
            .Skip((page.Page - 1) * page.PageSize)
            .Take(page.PageSize)
            .ToListAsync(ct);
        
        return new PagedResult<T>(items, page.Page, page.PageSize, TotalCount);
    }
}