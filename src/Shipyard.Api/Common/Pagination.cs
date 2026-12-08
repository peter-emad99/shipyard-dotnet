using Microsoft.EntityFrameworkCore;

namespace Shipyard.Api.Common;

/// <summary>Laravel's length-aware paginator JSON shape, so the Angular pagination component stays simple.</summary>
public sealed record Paginated<T>(
    IReadOnlyList<T> Data,
    int CurrentPage,
    int LastPage,
    int PerPage,
    int? From,
    int? To,
    int Total);

/// <summary>Cursor ("load more") page for infinite scrolling, keyed on a descending id.</summary>
public sealed record CursorPage<T>(IReadOnlyList<T> Data, string? NextCursor);

public static class PaginationExtensions
{
    /// <summary>Count + skip/take in one helper (Laravel: <c>-&gt;paginate($perPage)</c>).</summary>
    public static async Task<Paginated<T>> ToPaginatedAsync<T>(this IQueryable<T> query, int? page, int perPage, CancellationToken ct)
    {
        var current = Math.Max(page ?? 1, 1);
        var total = await query.CountAsync(ct);
        var items = await query.Skip((current - 1) * perPage).Take(perPage).ToListAsync(ct);
        var last = Math.Max((int)Math.Ceiling(total / (double)perPage), 1);
        int? from = items.Count == 0 ? null : ((current - 1) * perPage) + 1;
        int? to = items.Count == 0 ? null : from + items.Count - 1;

        return new Paginated<T>(items, current, last, perPage, from, to, total);
    }

    public static Paginated<TOut> Map<TIn, TOut>(this Paginated<TIn> page, Func<TIn, TOut> map) =>
        new(page.Data.Select(map).ToList(), page.CurrentPage, page.LastPage, page.PerPage, page.From, page.To, page.Total);
}
