namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>
/// The messages of the list's rule violations. They reach the caller as problem details
/// (<c>Conflict</c> is 409, <c>Invalid</c> 400, <c>NotFound</c> 404).
/// </summary>
public static class ShoppingListErrors
{
    public const string NotActive =
        "Only an active list can be changed this way. Reopen or restore it first.";

    public const string Archived = "The list is archived. Restore it first.";

    public const string NotCompleted = "Only a completed list can be reopened.";

    public const string NothingInCart =
        "Put at least one item in the cart before completing the trip.";

    public const string CurrencyLocked =
        "The currency can only change while no item has a price, so prices are never converted.";

    public const string CompletedListCorrections =
        "A completed list only takes corrections to prices, quantities and what was bought. Reopen it to change more.";

    public const string ItemNotFound = "The item is not on this list.";

    public const string TooManyItems = "A list can't have more than 500 items.";

    public const string BudgetNotPositive = "A budget must be more than zero.";

    public const string TooManyMembers = "A list can't be shared with more than 50 people.";

    public const string NotAMemberRole = "A member is an Editor or a Viewer.";

    public const string MemberNotFound = "That person isn't a member of this list.";

    public const string OwnerCannotLeave =
        "The owner can't leave their own list. Delete it instead.";
}
