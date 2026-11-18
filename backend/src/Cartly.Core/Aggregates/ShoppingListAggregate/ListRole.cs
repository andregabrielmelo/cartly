using Ardalis.SmartEnum;

namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>
/// What a person may do with a list. The owner is the list's <see cref="ShoppingList.OwnerId"/>;
/// members are <see cref="Editor"/>s (change items, complete the trip) or <see cref="Viewer"/>s
/// (read only). An invitation never makes an owner.
/// </summary>
public sealed class ListRole : SmartEnum<ListRole>
{
    public static readonly ListRole Owner = new(nameof(Owner), 1);
    public static readonly ListRole Editor = new(nameof(Editor), 2);
    public static readonly ListRole Viewer = new(nameof(Viewer), 3);

    private ListRole(string name, int value)
        : base(name, value) { }

    /// <summary>Whether a member can be given this role (by an invitation or a change).</summary>
    public bool IsMemberRole => this != Owner;

    public bool CanEditItems => this == Owner || this == Editor;
}
