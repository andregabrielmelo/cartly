namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>
/// Where a list is in its life: being shopped (<see cref="Active"/>), a finished trip in the
/// history (<see cref="Completed"/>), or set aside (<see cref="Archived"/>). The transitions are
/// <see cref="ShoppingList"/>'s methods. Stored by name.
/// </summary>
public enum ShoppingListStatus
{
    Active = 1,
    Completed = 2,
    Archived = 3,
}
