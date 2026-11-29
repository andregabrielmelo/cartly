namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>
/// What a person may do with a list. The owner is the list's <see cref="ShoppingList.OwnerId"/>;
/// members are <see cref="Editor"/>s (change items, complete the trip) or <see cref="Viewer"/>s
/// (read only). An invitation never makes an owner. Stored by name.
/// </summary>
public enum ShoppingListRole
{
    Owner = 1,
    Editor = 2,
    Viewer = 3,
}

public static class ListRoleExtensions
{
    extension(ShoppingListRole role)
    {
        /// <summary>Whether a member can be given this role (by an invitation or a change).</summary>
        public bool IsMemberRole => role is ShoppingListRole.Editor or ShoppingListRole.Viewer;

        public bool CanEditItems => role is ShoppingListRole.Owner or ShoppingListRole.Editor;
    }
}
