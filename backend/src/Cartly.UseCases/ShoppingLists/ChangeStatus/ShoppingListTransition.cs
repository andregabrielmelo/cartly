namespace Cartly.UseCases.ShoppingLists.ChangeStatus;

/// <summary>The status changes only an owner makes.</summary>
public enum ShoppingListTransition
{
    /// <summary>A completed list back to shopping.</summary>
    Reopen,

    /// <summary>Set aside, out of the active lists and the history.</summary>
    Archive,

    /// <summary>An archived list back to where it was.</summary>
    Restore,
}
