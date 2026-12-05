namespace Cartly.UseCases.Sorting;

/// <summary>
/// How a list query orders a collection: one field the query documents, ascending or descending.
/// The query service always adds the id as a tie-breaker, so pages are stable.
/// </summary>
/// <typeparam name="TField">The query's own enum of sortable fields.</typeparam>
public sealed record SortOrder<TField>(TField Field, bool Descending = false)
    where TField : struct, Enum
{
    /// <summary>The order as the API writes it: <c>name</c>, or <c>-name</c> when descending.</summary>
    public override string ToString() =>
        (Descending ? "-" : string.Empty) + Field.ToString().ToLowerInvariant();
}
