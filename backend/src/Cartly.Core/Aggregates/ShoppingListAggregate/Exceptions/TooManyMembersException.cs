namespace Cartly.Core.Aggregates.ShoppingListAggregate.Exceptions;

/// <summary>A list is already shared with <see cref="ShoppingList.MaxMembers"/> people.</summary>
public sealed class TooManyMembersException : DomainException
{
    public const string DefaultMessage = "A list can't be shared with more than 50 people.";

    public TooManyMembersException()
        : base(DefaultMessage) { }
}
