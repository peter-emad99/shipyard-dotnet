using System.Linq.Expressions;

namespace Shipyard.Api.Common;

/// <summary>
/// Small composable query helpers (Laravel: query scopes and Spatie Query Builder's allowed filters).
/// </summary>
public static class QueryExtensions
{
    /// <summary>Applies the filter only when the condition holds (Laravel: <c>-&gt;when($cond, fn)</c>).</summary>
    public static IQueryable<T> When<T>(this IQueryable<T> query, bool condition, Func<IQueryable<T>, IQueryable<T>> apply) =>
        condition ? apply(query) : query;

    public static IQueryable<T> WhereIf<T>(this IQueryable<T> query, bool condition, Expression<Func<T, bool>> predicate) =>
        condition ? query.Where(predicate) : query;

    /// <summary>Escapes % and _ for a LIKE/ILIKE "contains" pattern.</summary>
    public static string ContainsPattern(string term) =>
        "%" + term.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal) + "%";
}
