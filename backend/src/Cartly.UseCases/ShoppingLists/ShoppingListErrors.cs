using Cartly.Core.Aggregates.ShoppingListAggregate.Exceptions;

namespace Cartly.UseCases.ShoppingLists;

/// <summary>
/// The shopping list failures handlers report, each an <see cref="Error"/> with its code, type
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
        ErrorCodes.ShoppingListNotFound,
        "This list doesn't exist or isn't shared with you."
    );

    public static readonly Error ItemNotFound = Result.NotFound(
        ErrorCodes.ShoppingListItemNotFound,
        ShoppingListItemNotFoundException.DefaultMessage
    );

    public static readonly Error ItemNeedsQuantity = Result.Invalid(
        ErrorCodes.ShoppingListItemNeedsQuantity,
        "A unit needs a quantity."
    );

    public static readonly Error OwnerOnlyUpdate = Result.Forbidden(
        ErrorCodes.ShoppingListOwnerOnlyUpdate,
        "Only the list's owner can rename it or change its store."
    );

    public static readonly Error OwnerOnlyDelete = Result.Forbidden(
        ErrorCodes.ShoppingListOwnerOnlyDelete,
        "Only the list's owner can delete it."
    );

    public static readonly Error OwnerOnlyRemoveMember = Result.Forbidden(
        ErrorCodes.ShoppingListOwnerOnlyRemoveMember,
        "Only the list's owner can remove people."
    );

    public static readonly Error OwnerOnlyInvite = Result.Forbidden(
        ErrorCodes.ShoppingListOwnerOnlyInvite,
        "Only the list's owner can invite people."
    );

    public static readonly Error OwnerOnlyListInvitations = Result.Forbidden(
        ErrorCodes.ShoppingListOwnerOnlyListInvitations,
        "Only the list's owner can see its invitations."
    );

    public static readonly Error OwnerOnlyRevokeInvitation = Result.Forbidden(
        ErrorCodes.ShoppingListOwnerOnlyRevokeInvitation,
        "Only the list's owner can revoke its invitations."
    );
}
