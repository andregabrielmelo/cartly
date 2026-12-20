namespace Cartly.Core.Aggregates.ShoppingListAggregate.Exceptions;

/// <summary>The owner was asked to leave, or be removed from, their own list.</summary>
public sealed class OwnerCannotLeaveException : DomainException
{
    public const string DefaultMessage = "The owner can't leave their own list. Delete it instead.";

    public OwnerCannotLeaveException()
        : base(DefaultMessage) { }
}
