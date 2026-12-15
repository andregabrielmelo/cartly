using Cartly.Core.Aggregates.ShoppingListAggregate.Exceptions;

namespace Cartly.UseCases.ShoppingLists;

/// <summary>
/// The shopping list failures handlers report, each an <see cref="Error"/> with its type
/// and message, returned as is (<c>return ShoppingListErrors.NotFound;</c>); an error converts to
/// any <c>Result&lt;T&gt;</c>. The messages reach the caller as problem details. The aggregate's
/// own rules (a full list, the owner leaving) are exceptions it throws, in
/// <c>ShoppingListAggregate/Exceptions</c> (ADR 032).
/// </summary>
public static class ShoppingListErrors
{
    /// <summary>
    /// A list that doesn't exist, or that the caller isn't on: the same answer, so a list's
    /// existence isn't revealed to someone it isn't shared with.
    /// </summary>
    public static readonly Error NotFound = Result.NotFound(
        "This list doesn't exist or isn't shared with you."
    );

    public static readonly Error ItemNotFound = Result.NotFound(
        ShoppingListItemNotFoundException.DefaultMessage
    );

    public static readonly Error ItemNeedsQuantity = Result.Invalid("A unit needs a quantity.");

    /// <summary>
    /// An item id the client made that another list's item already has: an item's id is its key
    /// across every list.
    /// </summary>
    public static readonly Error ItemIdTaken = Result.Conflict(
        "This item id is already used. Add the item with a new id."
    );

    public static readonly Error OwnerOnlyUpdate = Result.Forbidden(
        "Only the list's owner can rename it or change its store."
    );

    public static readonly Error OwnerOnlyDelete = Result.Forbidden(
        "Only the list's owner can delete it."
    );

    public static readonly Error OwnerOnlyRemoveMember = Result.Forbidden(
        "Only the list's owner can remove people."
    );

    public static readonly Error OwnerOnlyInvite = Result.Forbidden(
        "Only the list's owner can invite people."
    );

    public static readonly Error OwnerOnlyListInvitations = Result.Forbidden(
        "Only the list's owner can see its invitations."
    );

    public static readonly Error OwnerOnlyRevokeInvitation = Result.Forbidden(
        "Only the list's owner can revoke its invitations."
    );
}
