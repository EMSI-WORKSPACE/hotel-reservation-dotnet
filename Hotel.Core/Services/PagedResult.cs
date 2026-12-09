using Microsoft.EntityFrameworkCore;

namespace Hotel.Core.Services;

// One page of a list, returned by SearchAsync methods (shared by all list screens)
public class PagedResult<T>
{
    public List<T> Items { get; init; } = [];
    public int TotalCount { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }

    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)Math.Max(1, PageSize)));
}

public static class PagingExtensions
{
    // Runs COUNT + SKIP/TAKE in the database. Page is clamped to the valid range.
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(this IQueryable<T> query, int page, int pageSize)
    {
        pageSize = Math.Max(1, pageSize);
        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);

        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedResult<T> { Items = items, TotalCount = total, Page = page, PageSize = pageSize };
    }
}
