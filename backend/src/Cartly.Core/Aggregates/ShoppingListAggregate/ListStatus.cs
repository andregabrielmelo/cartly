using Ardalis.SmartEnum;

namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>
/// Where a list is in its life: being shopped (<see cref="Active"/>), a finished trip in the
/// history (<see cref="Completed"/>), or set aside (<see cref="Archived"/>). The transitions are
/// <see cref="ShoppingList"/>'s methods.
/// </summary>
public sealed class ListStatus : SmartEnum<ListStatus>
{
    public static readonly ListStatus Active = new(nameof(Active), 1);
    public static readonly ListStatus Completed = new(nameof(Completed), 2);
    public static readonly ListStatus Archived = new(nameof(Archived), 3);

    private ListStatus(string name, int value)
        : base(name, value) { }
}
