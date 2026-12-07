namespace Cartly.Core.Aggregates.ShoppingListAggregate.Exceptions;

/// <summary>A list already has <see cref="ShoppingList.MaxItems"/> items, so no more can be added.</summary>
public sealed class TooManyItemsException : DomainException
{
    public const string DefaultMessage = "A list can't have more than 500 items.";

    public TooManyItemsException()
        : base(DefaultMessage) { }
}
