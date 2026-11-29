namespace Cartly.UseCases.ShoppingLists;

/// <summary>What a use case does to a list, which decides who may do it (<see cref="ShoppingListAccess"/>).</summary>
public enum ShoppingListAction
{
    /// <summary>Read the list, or leave it: anyone on it.</summary>
    Read,

    /// <summary>Add, change, check and remove items: anyone on it.</summary>
    Edit,

    /// <summary>Rename, change the store, delete, invite and remove people: the owner only.</summary>
    Manage,
}
