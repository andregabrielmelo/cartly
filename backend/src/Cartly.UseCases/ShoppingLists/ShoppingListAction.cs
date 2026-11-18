namespace Cartly.UseCases.ShoppingLists;

/// <summary>What a use case does to a list, which decides who may do it (<see cref="ShoppingListAccess"/>).</summary>
public enum ShoppingListAction
{
    /// <summary>Read the list or its history, shop it again, or leave it: any member.</summary>
    Read,

    /// <summary>Add, change, check and move items, complete the trip, correct prices: owner and editors.</summary>
    EditItems,

    /// <summary>
    /// Rename, store, budget and currency; reopen, archive, restore and delete; invite, revoke,
    /// change roles and remove members: the owner only.
    /// </summary>
    Manage,
}
