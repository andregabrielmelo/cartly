namespace Cartly.UseCases.ShoppingLists;

/// <summary>What a use case does to a list, which decides who may do it (<see cref="ShoppingListAccess"/>).</summary>
public enum ShoppingListAction
{
    /// <summary>Read the list or its history, or shop it again.</summary>
    Read,

    /// <summary>Add, change, check and move items, complete the trip, and correct prices.</summary>
    EditItems,

    /// <summary>Rename, store, budget and currency; reopen, archive, restore and delete.</summary>
    Manage,
}
