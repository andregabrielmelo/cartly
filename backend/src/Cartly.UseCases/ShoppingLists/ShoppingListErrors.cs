using Cartly.Core.Aggregates.ShoppingListAggregate.Exceptions;

namespace Cartly.UseCases.ShoppingLists;

/// <summary>
/// The shopping list failures handlers report, each a complete result with its status and
/// message, returned as is (<c>return ShoppingListErrors.NotFound;</c>); Ardalis.Result converts
/// it to any <c>Result&lt;T&gt;</c>. The messages reach the caller as problem details. The
/// aggregate's own rules (a full list, the owner leaving) are exceptions it throws, in
/// <c>ShoppingListAggregate/Exceptions</c> (ADR 032).
/// </summary>
public static class ShoppingListErrors
{
    /// <summary>
    /// A list that doesn't exist, or that the caller isn't on: the same answer, so a list's
    /// existence isn't revealed to someone it isn't shared with.
    /// </summary>
    public static readonly Result NotFound = Result.NotFound(
        "This list doesn't exist or isn't shared with you."
    );

    public static readonly Result ItemNotFound = Result.NotFound(
        ShoppingListItemNotFoundException.DefaultMessage
    );
}
