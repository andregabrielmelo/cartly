namespace Cartly.UseCases.ShoppingLists.GetShoppingList;

/// <summary>
/// The relations a client can ask <see cref="GetShoppingListQuery"/> to fill in (<c>expand</c>,
/// ADR 039). Without them the list comes with its items and members, but not the users' names.
/// </summary>
[Flags]
public enum ShoppingListExpansions
{
    None = 0,

    /// <summary>The owner's user (<c>owner</c>).</summary>
    Owner = 1,

    /// <summary>Each member's user (<c>members[].user</c>); the members themselves always come back.</summary>
    Members = 2,
}
