namespace Cartly.Core.Aggregates.ShoppingListAggregate.Errors;

/// <summary>
/// The list's rule violations, each a complete failure with its status and message, returned as
/// is (<c>return ShoppingListErrors.NotActive;</c>); Ardalis.Result converts it to any
/// <c>Result&lt;T&gt;</c>. The messages reach the caller as problem details
/// (<c>Conflict</c> is 409, <c>NotFound</c> 404, <c>Invalid</c> 400 on its field).
/// </summary>
public static class ShoppingListErrors
{
    public static readonly Result NotActive = Result.Conflict(
        "Only an active list can be changed this way. Reopen or restore it first."
    );

    public static readonly Result Archived = Result.Conflict(
        "The list is archived. Restore it first."
    );

    public static readonly Result NotCompleted = Result.Conflict(
        "Only a completed list can be reopened."
    );

    public static readonly Result NothingInCart = Result.Conflict(
        "Put at least one item in the cart before completing the trip."
    );

    public static readonly Result CurrencyLocked = Result.Conflict(
        "The currency can only change while no item has a price, so prices are never converted."
    );

    public static readonly Result CompletedListCorrections = Result.Conflict(
        "A completed list only takes corrections to prices, quantities and what was bought. Reopen it to change more."
    );

    public static readonly Result ItemNotFound = Result.NotFound("The item is not on this list.");

    public static readonly Result TooManyItems = Result.Conflict(
        "A list can't have more than 500 items."
    );

    public static readonly Result BudgetNotPositive = Result.Invalid(
        new ValidationError("budget", "A budget must be more than zero.")
    );

    public static readonly Result TooManyMembers = Result.Conflict(
        "A list can't be shared with more than 50 people."
    );

    public static readonly Result NotAMemberRole = Result.Invalid(
        new ValidationError("role", "A member is an Editor or a Viewer.")
    );

    public static readonly Result MemberNotFound = Result.NotFound(
        "That person isn't a member of this list."
    );

    public static readonly Result OwnerCannotLeave = Result.Conflict(
        "The owner can't leave their own list. Delete it instead."
    );
}
