namespace Cartly.Core.Aggregates.ShoppingListAggregate.Errors;

/// <summary>
/// The list's rule violations, each a complete failure with its status and message, returned as
/// is (<c>return ShoppingListErrors.ItemNotFound;</c>); Ardalis.Result converts it to any
/// <c>Result&lt;T&gt;</c>. The messages reach the caller as problem details
/// (<c>Conflict</c> is 409, <c>NotFound</c> 404).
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

    public static readonly Result ItemNotFound = Result.NotFound("The item is not on this list.");

    public static readonly Result TooManyItems = Result.Conflict(
        "A list can't have more than 500 items."
    );

    public static readonly Result TooManyMembers = Result.Conflict(
        "A list can't be shared with more than 50 people."
    );

    public static readonly Result OwnerCannotLeave = Result.Conflict(
        "The owner can't leave their own list. Delete it instead."
    );
}
