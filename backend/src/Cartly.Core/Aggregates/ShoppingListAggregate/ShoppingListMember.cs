using Cartly.Core.Aggregates.UserAggregate;

namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>Someone the owner shared the list with, as an editor or a viewer.</summary>
public class ShoppingListMember
{
    // For EF Core.
    private ShoppingListMember() { }

    internal ShoppingListMember(
        ShoppingListId listId,
        UserId userId,
        ListRole role,
        DateTimeOffset now
    )
    {
        ShoppingListId = listId;
        UserId = userId;
        Role = role;
        JoinedAtUtc = now;
    }

    public ShoppingListId ShoppingListId { get; private set; }

    public UserId UserId { get; private set; }

    public ListRole Role { get; private set; } = ListRole.Viewer;

    public DateTimeOffset JoinedAtUtc { get; private set; }

    internal void ChangeRole(ListRole role) => Role = role;
}
