namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>
/// Who someone is on a list: its <see cref="Owner"/> (the list's <see cref="ShoppingList.OwnerId"/>),
/// or a <see cref="Member"/> it was shared with. Members change items as the owner does; only the
/// owner manages the list itself (rename, delete, invite, remove people).
/// </summary>
public enum ShoppingListRole
{
    Owner = 1,
    Member = 2,
}
