using System.Linq.Expressions;

namespace Cartly.Infrastructure.Data.Queries;

/// <summary>
/// LINQ's <c>OrderBy</c> and <c>ThenBy</c> with the direction as an argument, so a list query
/// service maps each sort field once instead of once per direction.
/// </summary>
internal static class OrderingExtensions
{
    public static IOrderedQueryable<T> OrderBy<T, TKey>(
        this IQueryable<T> source,
        Expression<Func<T, TKey>> key,
        bool descending
    ) => descending ? source.OrderByDescending(key) : source.OrderBy(key);

    public static IOrderedQueryable<T> ThenBy<T, TKey>(
        this IOrderedQueryable<T> source,
        Expression<Func<T, TKey>> key,
        bool descending
    ) => descending ? source.ThenByDescending(key) : source.ThenBy(key);
}
