using Ardalis.GuardClauses;
using Cartly.Core.Aggregates.InvitationAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Exceptions;
using Cartly.Core.Aggregates.UserAggregate;
using Cartly.Core.Enumerations;

namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>
/// A shopping list and its items: the aggregate root, and the unit of consistency. Every change
/// goes through a method here. Any change inside it, even to one item, raises the list's
/// <see cref="Version"/> when it's saved (Infrastructure's <c>OptimisticLockInterceptor</c>), so
/// EF Core's check on that version detects two writes that race (ADR 024).
/// </summary>
/// <remarks>
/// A list is open until its owner deletes it. Items are added, edited, checked when they go in
/// the cart and removed at any time; checking is absolute, never a toggle, so repeating it is
/// harmless.
/// </remarks>
public class ShoppingList
    : EntityBase<ShoppingList, ShoppingListId>,
        IHasTimestamps,
        IAggregateRoot,
        IHasOptimisticLock
{
    public const int MaxItems = 500;

    public const int MaxMembers = 50;

    /// <summary>
    /// How many open invitations the list may have. Whether one is open is the invitation's own
    /// state, so the use case that adds one counts them.
    /// </summary>
    public const int MaxOpenInvitations = 20;

    // For EF Core.
    private ShoppingList() { }

    private ShoppingList(
        ShoppingListId id,
        UserId ownerId,
        ShoppingListName name,
        Currency currency,
        StoreName? store
    )
    {
        Id = id;
        OwnerId = ownerId;
        Name = name;
        Currency = currency;
        Store = store;
    }

    public UserId OwnerId { get; private set; }

    public ShoppingListName Name { get; private set; }

    public StoreName? Store { get; private set; }

    /// <summary>The currency of every price on the list, fixed when the list is created.</summary>
    public Currency Currency { get; private set; } = Currency.BRL;

    /// <summary>Set by Infrastructure's <c>TimestampInterceptor</c> when the list is added.</summary>
    public DateTimeOffset CreatedAtUtc { get; private set; }

    /// <summary>
    /// Moved forward by Infrastructure's <c>TimestampInterceptor</c> on every save that changes
    /// the list or anything in it.
    /// </summary>
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    /// <summary>
    /// The aggregate's version (ADR 024), sent to clients as the list's ETag; raised on each save
    /// that changes the list, never by the list itself.
    /// </summary>
    public int Version { get; private set; } = 1;

    private readonly List<ShoppingListItem> _items = [];

    private readonly List<ShoppingListMember> _members = [];

    private readonly List<ShoppingListInvitation> _invitations = [];

    public IReadOnlyCollection<ShoppingListItem> Items => _items.AsReadOnly();

    public IReadOnlyCollection<ShoppingListMember> Members => _members.AsReadOnly();

    /// <summary>
    /// Every invitation made to the list, open or not. Loaded only by
    /// <c>ShoppingListWithInvitationsSpecification</c>.
    /// </summary>
    public IReadOnlyCollection<ShoppingListInvitation> Invitations => _invitations.AsReadOnly();

    public ShoppingListTotals Totals => ShoppingListTotals.For(_items, Currency);

    public static ShoppingList Create(
        UserId ownerId,
        ShoppingListName name,
        Currency currency,
        StoreName? store
    ) => new(ShoppingListId.New(), ownerId, name, Guard.Against.Null(currency), store);

    public bool IsOwnedBy(UserId? userId) => userId is not null && OwnerId == userId.Value;

    /// <summary>The role <paramref name="userId"/> has on the list, or null when they have none.</summary>
    public ShoppingListRole? RoleOf(UserId? userId)
    {
        if (userId is null)
        {
            return null;
        }

        var id = userId.Value;
        if (OwnerId == id)
        {
            return ShoppingListRole.Owner;
        }

        return _members.Any(member => member.UserId == id) ? ShoppingListRole.Member : null;
    }

    /// <summary>
    /// Shares the list with <paramref name="userId"/>. Idempotent: someone already on the list
    /// stays as they are.
    /// </summary>
    public void AddMember(UserId userId, DateTimeOffset now)
    {
        if (RoleOf(userId) is not null)
        {
            return;
        }

        if (_members.Count >= MaxMembers)
        {
            throw new TooManyMembersException();
        }

        _members.Add(new ShoppingListMember(Id, userId, now));
    }

    /// <summary>
    /// Takes a member off the list, whether the owner removes them or they leave. Removing
    /// someone who isn't a member succeeds; the owner can't be removed.
    /// </summary>
    public void RemoveMember(UserId userId)
    {
        if (OwnerId == userId)
        {
            throw new OwnerCannotLeaveException();
        }
        var member = _members.FirstOrDefault(member => member.UserId == userId);
        if (member is not null)
        {
            _members.Remove(member);
        }
    }

    /// <summary>
    /// Makes an invitation open this list. Idempotent: one already linked stays as it is.
    /// </summary>
    public void AddInvitation(InvitationId invitationId)
    {
        if (!HasInvitation(invitationId))
        {
            _invitations.Add(new ShoppingListInvitation(Id, invitationId));
        }
    }

    /// <summary>Whether the invitation opens this list.</summary>
    public bool HasInvitation(InvitationId invitationId) =>
        _invitations.Any(invitation => invitation.InvitationId == invitationId);

    public void Rename(ShoppingListName name) => Name = name;

    public void SetStore(StoreName? store) => Store = store;

    /// <summary>
    /// Adds an item at the end of the list. Idempotent on the id: adding an item that's already
    /// there (a retried request) leaves it unchanged.
    /// </summary>
    public void AddItem(
        ShoppingListItemId id,
        ShoppingListItemName name,
        ShoppingListItemNote? note,
        Quantity? quantity,
        Money? unitPrice,
        UserId addedBy,
        DateTimeOffset now
    )
    {
        if (FindItem(id) is not null)
        {
            return;
        }
        if (_items.Count >= MaxItems)
        {
            throw new TooManyItemsException();
        }
        EnsureCurrency(unitPrice);

        var position = _items.Count == 0 ? 1d : _items.Max(item => item.Position) + 1d;
        var item = new ShoppingListItem(id, Id, name, position, addedBy, now);
        item.SetNote(note);
        item.SetQuantityAndUnitPrice(quantity, unitPrice);
        _items.Add(item);
    }

    /// <summary>Edits an item's fields, like a PATCH: only the fields given change.</summary>
    public void UpdateItem(ShoppingListItemId id, ShoppingListItemChanges changes)
    {
        Guard.Against.Null(changes);
        var item = FindItem(id);
        if (item is null)
        {
            throw new ShoppingListItemNotFoundException();
        }
        if (changes.UnitPrice.TryGetValue(out var newUnitPrice))
        {
            EnsureCurrency(newUnitPrice);
        }

        if (changes.Name.TryGetValue(out var name))
        {
            item.Rename(name);
        }
        if (changes.Note.TryGetValue(out var note))
        {
            item.SetNote(note);
        }
        if (changes.Quantity.IsSpecified || changes.UnitPrice.IsSpecified)
        {
            item.SetQuantityAndUnitPrice(
                changes.Quantity.GetValueOr(item.Quantity),
                changes.UnitPrice.GetValueOr(item.UnitPrice)
            );
        }
    }

    /// <summary>Puts an item in the cart or takes it out. Absolute, so sending it twice changes nothing.</summary>
    public void SetItemChecked(
        ShoppingListItemId id,
        bool isChecked,
        UserId actor,
        DateTimeOffset now
    )
    {
        var item = FindItem(id);
        if (item is null)
        {
            throw new ShoppingListItemNotFoundException();
        }
        item.SetChecked(isChecked, actor, now);
    }

    /// <summary>Removes an item. Removing one that's already gone changes nothing, so a retry is harmless.</summary>
    public void RemoveItem(ShoppingListItemId id)
    {
        var item = FindItem(id);
        if (item is not null)
        {
            _items.Remove(item);
        }
    }

    private ShoppingListItem? FindItem(ShoppingListItemId id) =>
        _items.FirstOrDefault(item => item.Id == id);

    // Every price on a list is in the list's currency. Each item also stores its price's currency
    // (unit_price_currency) for a simple mapping; this check, not the database, keeps the two
    // the same.
    private void EnsureCurrency(Money? unitPrice)
    {
        if (unitPrice is not null && unitPrice.Currency != Currency)
        {
            throw new InvalidOperationException(
                $"An item's price must be in the list's currency, {Currency.Code}."
            );
        }
    }
}
