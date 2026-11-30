using Sortiment.Core;

namespace Sortiment.Api.Http;

/// <summary>
/// One page of a list, in code order.
/// </summary>
/// <param name="Items">The items of the page.</param>
/// <param name="Next">
/// The cursor of the next page, passed as <c>after</c>, or <see langword="null"/> on the last page.
/// </param>
internal sealed record Page<T>(IReadOnlyList<T> Items, string? Next);

/// <summary>
/// Cursor paging by code (ADR 0022): a page holds the items after the cursor, and its <c>next</c> cursor is the code
/// of its last item.
/// </summary>
internal static class Paging
{
    public const int DefaultLimit = 50;
    public const int MaxLimit = 100;

    /// <summary>
    /// Checks the <c>limit</c> of a list request.
    /// </summary>
    public static Result<int> Limit(int? limit) =>
        limit switch
        {
            null => Result.Success(DefaultLimit),
            >= 1 and <= MaxLimit => Result.Success(limit.Value),
            _ => Result.Failure<int>(ApiErrors.OutOfRange("limit", $"must be between 1 and {MaxLimit}")),
        };

    /// <summary>
    /// Takes the page after a cursor from items, ordered ordinally by their code.
    /// </summary>
    public static Page<TResponse> Take<T, TResponse>(
        IEnumerable<T> items,
        Func<T, string> code,
        string? after,
        int limit,
        Func<IReadOnlyList<T>, IReadOnlyList<TResponse>> map)
    {
        var page = items
            .Where(item => after is null || string.CompareOrdinal(code(item), after) > 0)
            .OrderBy(code, StringComparer.Ordinal)
            .Take(limit + 1)
            .ToList();
        var hasMore = page.Count > limit;
        if (hasMore)
        {
            page.RemoveAt(limit);
        }

        return new Page<TResponse>(map(page), hasMore ? code(page[^1]) : null);
    }
}
