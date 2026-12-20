using Cartly.Core.Aggregates.ShoppingListAggregate.Exceptions;
using Cartly.Core.Enumerations;
using Cartly.Core.ValueObjects;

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
    /// A quantity <see cref="Quantity"/> refuses in <paramref name="unit"/>. The request validator
    /// checks the rest, but when no unit is sent only the handler knows the item's.
    /// </summary>
    public static Error ItemQuantityInvalid(MeasurementUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        return Result.Invalid(
            unit.AllowsFraction
                ? $"A quantity must be more than zero, with at most {Quantity.MaxDecimals} decimal places."
                : $"A quantity in {unit.Name} must be a whole number."
        );
    }

    /// <summary>
    /// A unit price <see cref="Money"/> refuses in the list's <paramref name="currency"/>, which
    /// the request validator doesn't know.
    /// </summary>
    public static Error ItemPriceInvalid(Currency currency)
    {
        ArgumentNullException.ThrowIfNull(currency);
        return Result.Invalid(
            $"An amount in {currency.Code} can't be negative or have more than {currency.MinorUnits} decimal places."
        );
    }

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

    /// <summary>A caller without <c>invitations:email</c>, which only guests lack (ADR 048).</summary>
    public static readonly Error EmailInviteNotAllowed = Result.Forbidden(
        "Guest accounts can't invite people by email. Create an invite link instead."
    );

    public static readonly Error OwnerOnlyListInvitations = Result.Forbidden(
        "Only the list's owner can see its invitations."
    );

    public static readonly Error OwnerOnlyRevokeInvitation = Result.Forbidden(
        "Only the list's owner can revoke its invitations."
    );

    public static readonly Error TooManyOpenInvitations = Result.Conflict(
        "A list can't have more than 20 open invitations. Revoke some first."
    );
}
