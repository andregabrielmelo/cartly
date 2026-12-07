namespace Cartly.Core.Aggregates.ShoppingListAggregate.Exceptions;

/// <summary>
/// An action named an item that isn't on the list. Web's <c>DomainExceptionMiddleware</c> answers it
/// with 404 rather than 409.
/// </summary>
public sealed class ShoppingListItemNotFoundException : DomainException
{
    public const string DefaultMessage = "The item is not on this list.";

    public ShoppingListItemNotFoundException()
        : base(DefaultMessage) { }
}
