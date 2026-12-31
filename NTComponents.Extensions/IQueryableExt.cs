using System.Linq.Expressions;
using NTComponents.Virtualization;

namespace NTComponents.Extensions;

/// <summary>
///     Extension methods for <see cref="IQueryable{T}" /> to add additional functionality for sorting, filtering and paging operations.
/// </summary>
public static class IQueryableExt {

    /// <summary>
    ///     Applies sorting and paging to an <see cref="IQueryable{T}" /> based on the provided request parameters.
    /// </summary>
    /// <typeparam name="T">The type of elements in the query.</typeparam>
    /// <param name="query">The source query to apply operations to.</param>
    /// <param name="request">The request containing sorting and paging parameters.</param>
    /// <returns>A sorted <see cref="IQueryable{T}" /> with paging applied.</returns>
    public static IQueryable<T> Apply<T>(this IQueryable<T> query, NTItemsProviderRequest request) {
        if (request.SortOnProperties.Count > 0) {
            query = query.OrderBy(request.SortOnProperties);
        }

        if (request.StartIndex != 0) {
            query = query.Skip(request.StartIndex);
        }

        if (request.Count.HasValue) {
            query = query.Take(request.Count.Value);
        }

        return query;
    }

    /// <summary>
    ///     Applies sorting and paging to an <see cref="IQueryable{T}" />, within limits the caller of an endpoint cannot exceed.
    /// </summary>
    /// <remarks>
    ///     Use this when the request comes from outside the app. Without limits, a caller can ask for every row, or learn about a
    ///     property the endpoint never returns by sorting on it. Sorts on any property not listed are ignored.
    /// </remarks>
    /// <typeparam name="T">The type of elements in the query.</typeparam>
    /// <param name="query">             The source query to apply operations to.</param>
    /// <param name="request">           The request containing sorting and paging parameters.</param>
    /// <param name="maxCount">          The most rows to return, also when the request names no count. Allow at least the largest page the grid asks for.</param>
    /// <param name="sortableProperties">The names of the properties the caller can sort on, in any case. Nested properties use dot notation.</param>
    /// <returns>A sorted <see cref="IQueryable{T}" /> with paging applied.</returns>
    public static IQueryable<T> Apply<T>(this IQueryable<T> query, NTItemsProviderRequest request, int maxCount, params string[] sortableProperties) {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxCount);
        var sorts = request.SortOnProperties.Where(sort => sortableProperties.Contains(sort.Key, StringComparer.OrdinalIgnoreCase)).DistinctBy(sort => sort.Key, StringComparer.OrdinalIgnoreCase);

        // SQLite reads a negative count as no limit at all.
        return query.Apply(request with { StartIndex = Math.Max(0, request.StartIndex), Count = Math.Clamp(request.Count ?? maxCount, 0, maxCount), Sorts = [.. sorts.Select(sort => $"{sort.Key},{sort.Value}")] });
    }

    /// <summary>
    ///     Builds the Queryable functions using a TSource property name.
    /// </summary>
    /// <typeparam name="T">The type of elements in the query.</typeparam>
    /// <param name="query">       The source query.</param>
    /// <param name="methodName">  The name of the method to call on the Queryable type.</param>
    /// <param name="propertyName">The name of the property to sort by. Can be a nested property using dot notation.</param>
    /// <returns>An <see cref="IOrderedQueryable{T}" /> sorted according to the specified method and property.</returns>
    private static IOrderedQueryable<T> CallOrderedQueryable<T>(this IQueryable<T> query, string methodName, string propertyName) {
        var param = Expression.Parameter(typeof(T), "x");

        var body = propertyName.Split('.').Aggregate<string, Expression>(param, Expression.PropertyOrField);

        return (IOrderedQueryable<T>)query.Provider.CreateQuery(Expression.Call(typeof(Queryable), methodName, new Type[] { typeof(T), body.Type }, query.Expression, Expression.Lambda(body, param)));
    }

    /// <summary>
    ///     Orders the elements of a sequence in ascending order according to a specified property name.
    /// </summary>
    /// <typeparam name="T">The type of elements in the query.</typeparam>
    /// <param name="query">       The source query.</param>
    /// <param name="propertyName">The name of the property to sort by.</param>
    /// <returns>An <see cref="IOrderedQueryable{T}" /> whose elements are sorted in ascending order.</returns>
    private static IOrderedQueryable<T> OrderBy<T>(this IQueryable<T> query, string propertyName) {
        return CallOrderedQueryable(query, "OrderBy", propertyName);
    }

    /// <summary>
    ///     Orders the elements of a sequence according to multiple properties and sort directions.
    /// </summary>
    /// <typeparam name="T">The type of elements in the query.</typeparam>
    /// <param name="query"> The source query.</param>
    /// <param name="sortOn">A collection of key-value pairs where the key is the property name and the value is the sort direction.</param>
    /// <returns>An <see cref="IOrderedQueryable{T}" /> whose elements are sorted according to the specified properties and directions.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the sortOn collection is empty.</exception>
    private static IOrderedQueryable<T> OrderBy<T>(this IQueryable<T> query, IEnumerable<KeyValuePair<string, SortDirection>> sortOn) {
        if (!sortOn.Any()) {
            throw new InvalidOperationException("Attempted to sort on a query with an empty list of sorts");
        }
        IOrderedQueryable<T> result;

        var firstSort = sortOn.First();

        result = firstSort.Value == SortDirection.Descending ? query.OrderByDescending(firstSort.Key) : query.OrderBy(firstSort.Key);

        foreach (var sort in sortOn.Skip(1)) {
            result = sort.Value == SortDirection.Descending ? result.ThenByDescending(sort.Key) : result.ThenBy(sort.Key);
        }

        return result;
    }

    /// <summary>
    ///     Orders the elements of a sequence in descending order according to a specified property name.
    /// </summary>
    /// <typeparam name="T">The type of elements in the query.</typeparam>
    /// <param name="query">       The source query.</param>
    /// <param name="propertyName">The name of the property to sort by.</param>
    /// <returns>An <see cref="IOrderedQueryable{T}" /> whose elements are sorted in descending order.</returns>
    private static IOrderedQueryable<T> OrderByDescending<T>(this IQueryable<T> query, string propertyName) => CallOrderedQueryable(query, "OrderByDescending", propertyName);

    /// <summary>
    ///     Performs a subsequent ordering of the elements in a sequence in ascending order according to a specified property name.
    /// </summary>
    /// <typeparam name="T">The type of elements in the query.</typeparam>
    /// <param name="query">       The source query.</param>
    /// <param name="propertyName">The name of the property to sort by.</param>
    /// <returns>An <see cref="IOrderedQueryable{T}" /> whose elements are sorted according to an additional key.</returns>
    private static IOrderedQueryable<T> ThenBy<T>(this IOrderedQueryable<T> query, string propertyName) => CallOrderedQueryable(query, "ThenBy", propertyName);

    /// <summary>
    ///     Performs a subsequent ordering of the elements in a sequence in descending order according to a specified property name.
    /// </summary>
    /// <typeparam name="T">The type of elements in the query.</typeparam>
    /// <param name="query">       The source query.</param>
    /// <param name="propertyName">The name of the property to sort by.</param>
    /// <returns>An <see cref="IOrderedQueryable{T}" /> whose elements are sorted in descending order according to an additional key.</returns>
    private static IOrderedQueryable<T> ThenByDescending<T>(this IOrderedQueryable<T> query, string propertyName) => CallOrderedQueryable(query, "ThenByDescending", propertyName);
}
